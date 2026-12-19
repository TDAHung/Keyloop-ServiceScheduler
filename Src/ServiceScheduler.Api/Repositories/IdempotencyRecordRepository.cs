using Microsoft.EntityFrameworkCore;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Models;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class IdempotencyRecordRepository(ServiceSchedulerDbContext context)
    : BaseRepository<IdempotencyRecord>(context), IIdempotencyRecordRepository
{
    public async Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        // PostgreSQL only accepts UTC values for timestamptz parameters.
        var nowUtc = now.ToUniversalTime();

        return await Set
            .Where(r => r.ExpiresAtUtc <= nowUtc)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
