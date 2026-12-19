using ServiceScheduler.Api.Models;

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
}
