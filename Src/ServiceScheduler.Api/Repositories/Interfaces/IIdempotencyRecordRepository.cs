using ServiceScheduler.Api.Models;

namespace ServiceScheduler.Api.Repositories.Interfaces;

public interface IIdempotencyRecordRepository : IBaseRepository<IdempotencyRecord>
{
    /// <summary>Deletes every record that expired at or before <paramref name="now"/>, in one SQL statement.
    /// Returns the number of records deleted.</summary>
    Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
}
