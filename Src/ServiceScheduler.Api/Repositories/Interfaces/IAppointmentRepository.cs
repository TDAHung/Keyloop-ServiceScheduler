using ModelContracts.Models;
using ServiceScheduler.Api.Models.Enums;

namespace ServiceScheduler.Api.Repositories.Interfaces;

public interface IAppointmentRepository : IBaseRepository<Appointment>
{
    /// <summary>The dealership's confirmed appointments that overlap the half-open window
    /// [<paramref name="from"/>, <paramref name="to"/>). An appointment that ends exactly at
    /// <paramref name="from"/>, or starts exactly at <paramref name="to"/>, does not overlap.</summary>
    Task<List<Appointment>> GetConfirmedOverlappingAsync(
        Guid dealershipId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);

    /// <summary>True when the vehicle already has a confirmed appointment, at any dealership, that overlaps
    /// the half-open window [<paramref name="from"/>, <paramref name="to"/>).</summary>
    Task<bool> IsVehicleBookedAsync(
        Guid vehicleId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);

    /// <summary>The appointment with its dealership, customer, vehicle, service type, technician and bay, or
    /// null when no appointment has that ID. Untracked.</summary>
    Task<Appointment?> GetWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Saves a booking in one transaction: the idempotency record first (when there is one), then the
    /// appointment. Either both are saved or neither is. Bookings for the same dealership are saved one at a time.
    /// Losing a race for the bay, technician, vehicle or key is
    /// returned as a <see cref="BookingSaveResult"/>; any other database failure is thrown. Nothing stays tracked
    /// after a failure, so the caller can try again with a new appointment.</summary>
    Task<BookingSaveResult> SaveBookingAsync(
        Appointment appointment, IdempotencyRecord? idempotencyRecord, CancellationToken cancellationToken = default);
}
