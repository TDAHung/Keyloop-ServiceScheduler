using Microsoft.EntityFrameworkCore;
using ModelContracts.Models;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class TechnicianRepository(ServiceSchedulerDbContext context)
    : BaseRepository<Technician>(context), ITechnicianRepository
{
    public async Task<List<Technician>> GetQualifiedAsync(
        Guid dealershipId, Guid serviceTypeId, CancellationToken cancellationToken = default)
        => await Query()
            .Where(t => t.DealershipId == dealershipId
                        && t.IsActive
                        && t.Skills.Any(s => s.ServiceTypeId == serviceTypeId))
            .OrderBy(t => t.Name)
            .ThenBy(t => t.Id)
            .ToListAsync(cancellationToken);
}
