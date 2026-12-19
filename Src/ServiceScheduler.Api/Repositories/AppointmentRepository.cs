using Microsoft.EntityFrameworkCore;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Models;
using ServiceScheduler.Api.Models.Enums;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class AppointmentRepository(ServiceSchedulerDbContext context)
    : BaseRepository<Appointment>(context), IAppointmentRepository
{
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
}
