using ServiceScheduler.Api.Models;

namespace ServiceScheduler.Api.Repositories.Interfaces;

public interface ITechnicianRepository : IBaseRepository<Technician>
{
    /// <summary>The dealership's active technicians who are qualified for the service type, in a stable order.</summary>
    Task<List<Technician>> GetQualifiedAsync(
        Guid dealershipId, Guid serviceTypeId, CancellationToken cancellationToken = default);
}
