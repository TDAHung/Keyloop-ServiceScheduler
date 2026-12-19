using ModelContracts.Common;
using ModelContracts.DTOs.Availability;

namespace ServiceScheduler.Api.Services.Interfaces;

public interface IAvailabilityService
{
    /// <summary>Lists the start times that can be booked on one dealership-local date. Nothing is held: a slot
    /// listed here can be taken before the client books it.</summary>
    Task<ServiceResponse<AvailabilityDto>> GetAsync(
        GetAvailabilityRequest request, CancellationToken cancellationToken = default);
}
