using Microsoft.EntityFrameworkCore;
using ModelContracts.Models;
using Npgsql;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Models.Enums;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class AppointmentRepository(ServiceSchedulerDbContext context)
    : BaseRepository<Appointment>(context), IAppointmentRepository
{
    // Constraint names from the InitialCreate migration.
    private const string BayOverlapConstraint = "ex_appointments_bay_overlap";
    private const string TechnicianOverlapConstraint = "ex_appointments_technician_overlap";
    private const string VehicleOverlapConstraint = "ex_appointments_vehicle_overlap";
    private const string IdempotencyKeyConstraint = "pk_idempotency_records";

    // A booking that has to wait for a competing one gives up after this long, so a request never hangs on a lock.
    private const string SetLockTimeoutSql = "SET LOCAL lock_timeout = '3s'";

    public async Task<List<Appointment>> GetConfirmedOverlappingAsync(
        Guid dealershipId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        // PostgreSQL only accepts UTC values for timestamptz parameters.
        var fromUtc = from.ToUniversalTime();
        var toUtc = to.ToUniversalTime();

        return await Query()
            .Where(a => a.DealershipId == dealershipId
                        && a.Status == AppointmentStatus.Confirmed
                        && a.StartUtc < toUtc
                        && a.EndUtc > fromUtc)
            .OrderBy(a => a.StartUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsVehicleBookedAsync(
        Guid vehicleId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        var fromUtc = from.ToUniversalTime();
        var toUtc = to.ToUniversalTime();

        return await Query()
            .AnyAsync(a => a.VehicleId == vehicleId
                           && a.Status == AppointmentStatus.Confirmed
                           && a.StartUtc < toUtc
                           && a.EndUtc > fromUtc,
                cancellationToken);
    }

    public async Task<Appointment?> GetWithDetailsAsync(Guid id, CancellationToken cancellationToken = default)
        => await Query()
            .Include(a => a.Dealership)
            .Include(a => a.Customer)
            .Include(a => a.Vehicle)
            .Include(a => a.ServiceType)
            .Include(a => a.Technician)
            .Include(a => a.ServiceBay)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<BookingSaveResult> SaveBookingAsync(
        Appointment appointment, IdempotencyRecord? idempotencyRecord, CancellationToken cancellationToken = default)
    {
        var savingKey = false;

        try
        {
            await InTransactionAsync(async () =>
            {
                await Context.Database.ExecuteSqlRawAsync(SetLockTimeoutSql, cancellationToken);

                if (idempotencyRecord is not null)
                {
                    // Saved first: a second request with the same key waits here until this transaction ends,
                    // then sees either the finished booking or nothing at all.
                    savingKey = true;
                    idempotencyRecord.AppointmentId = null;
                    Context.Add(idempotencyRecord);
                    await Context.SaveChangesAsync(cancellationToken);
                    savingKey = false;

                    idempotencyRecord.AppointmentId = appointment.Id;
                }

                // Bookings for one dealership are written one at a time. Two transactions that insert overlapping
                // rows at the same moment each wait for the other, and PostgreSQL then has to break the deadlock a
                // second later. Queued here, the second one sees the first already saved and is refused at once.
                await Context.Database.ExecuteSqlAsync(
                    $"SELECT 1 FROM dealerships WHERE id = {appointment.DealershipId} FOR NO KEY UPDATE", cancellationToken);

                Set.Add(appointment);
                await Context.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            return BookingSaveResult.Saved;
        }
        catch (Exception ex) when (ToSaveResult(ex, savingKey) is { } result)
        {
            Detach(appointment, idempotencyRecord);
            return result;
        }
        catch
        {
            Detach(appointment, idempotencyRecord);
            throw;
        }
    }

    /// <summary>The booking outcome a database error stands for, or null when it is a real failure.</summary>
    private static BookingSaveResult? ToSaveResult(Exception exception, bool savingKey)
    {
        var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;

        return postgres switch
        {
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: BayOverlapConstraint }
                => BookingSaveResult.BayTaken,
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: TechnicianOverlapConstraint }
                => BookingSaveResult.TechnicianTaken,
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: VehicleOverlapConstraint }
                => BookingSaveResult.VehicleTaken,
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: IdempotencyKeyConstraint }
                => BookingSaveResult.IdempotencyKeyTaken,
            { SqlState: PostgresErrorCodes.LockNotAvailable }
                => savingKey ? BookingSaveResult.IdempotencyKeyInProgress : BookingSaveResult.LockTimedOut,
            { SqlState: PostgresErrorCodes.DeadlockDetected }
                => BookingSaveResult.Deadlocked,
            _ => null
        };
    }

    /// <summary>Stops tracking the rows of a failed booking, so the next SaveChanges on this context does not try
    /// to insert them again.</summary>
    private void Detach(Appointment appointment, IdempotencyRecord? idempotencyRecord)
    {
        Context.Entry(appointment).State = EntityState.Detached;

        if (idempotencyRecord is not null)
            Context.Entry(idempotencyRecord).State = EntityState.Detached;
    }
}
