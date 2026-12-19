using ServiceScheduler.Api.Models;

namespace ServiceScheduler.Api.Repositories.Interfaces;

public interface IServiceBayRepository : IBaseRepository<ServiceBay>
{
    /// <summary>The dealership's bays that can be booked, in a stable order.</summary>
    Task<List<ServiceBay>> GetActiveAsync(Guid dealershipId, CancellationToken cancellationToken = default);
}
