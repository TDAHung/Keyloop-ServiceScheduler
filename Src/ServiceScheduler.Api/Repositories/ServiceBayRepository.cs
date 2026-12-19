using Microsoft.EntityFrameworkCore;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Models;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class ServiceBayRepository(ServiceSchedulerDbContext context)
    : BaseRepository<ServiceBay>(context), IServiceBayRepository
{
    public async Task<List<ServiceBay>> GetActiveAsync(Guid dealershipId, CancellationToken cancellationToken = default)
        => await Query()
            .Where(b => b.DealershipId == dealershipId && b.IsActive)
            .OrderBy(b => b.Name)
            .ThenBy(b => b.Id)
            .ToListAsync(cancellationToken);
}
