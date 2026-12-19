using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class BaseRepository<T>(DbContext context) : IBaseRepository<T> where T : class
{
    protected readonly DbContext Context = context;

    protected DbSet<T> Set => Context.Set<T>();

    public async Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default)
        => await Set.FindAsync([id], cancellationToken);

    public async Task<List<T>> ListAsync(
        Expression<Func<T, bool>>? predicate = null,
        Expression<Func<T, object>>? orderBy = null,
        bool descending = false,
        int? take = null,
        CancellationToken cancellationToken = default)
        => await Filter(predicate, orderBy, descending, take).ToListAsync(cancellationToken);

    public async Task<List<TResult>> SelectAsync<TResult>(
        Expression<Func<T, TResult>> selector,
        Expression<Func<T, bool>>? predicate = null,
        Expression<Func<T, object>>? orderBy = null,
        bool descending = false,
        int? take = null,
        CancellationToken cancellationToken = default)
        => await Filter(predicate, orderBy, descending, take)
            .Select(selector)
            .ToListAsync(cancellationToken);

    public async Task<TResult?> SelectFirstOrDefaultAsync<TResult>(
        Expression<Func<T, TResult>> selector,
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default)
        => await Set.AsNoTracking()
            .Where(predicate)
            .Select(selector)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
        => await Set.FirstOrDefaultAsync(predicate, cancellationToken);

    public async Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
        => await Set.AnyAsync(predicate, cancellationToken);

    public async Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default)
        => predicate is null
            ? await Set.CountAsync(cancellationToken)
            : await Set.CountAsync(predicate, cancellationToken);

    public async Task AddAsync(T entity, CancellationToken cancellationToken = default)
        => await Set.AddAsync(entity, cancellationToken);

    public void Remove(T entity)
        => Set.Remove(entity);

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => await Context.SaveChangesAsync(cancellationToken);

    public IQueryable<T> Query()
        => Set.AsNoTracking();

    /// <summary>Runs <paramref name="work"/> inside one database transaction, so EF writes and Dapper commands
    /// either all land or none do. Joins a transaction already in progress, which makes it safe to nest.</summary>
    protected async Task<TResult> InTransactionAsync<TResult>(
        Func<Task<TResult>> work, CancellationToken cancellationToken = default)
    {
        if (Context.Database.CurrentTransaction is not null)
            return await work();

        await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        var result = await work();
        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    /// <inheritdoc cref="InTransactionAsync{TResult}"/>
    protected async Task InTransactionAsync(
        Func<Task> work, CancellationToken cancellationToken = default)
        => await InTransactionAsync<object?>(async () => { await work(); return null; }, cancellationToken);

    /// <summary>Shared where/order/take pipeline behind the list and projection methods.</summary>
    private IQueryable<T> Filter(
        Expression<Func<T, bool>>? predicate,
        Expression<Func<T, object>>? orderBy,
        bool descending,
        int? take)
    {
        var query = Set.AsNoTracking().AsQueryable();

        if (predicate is not null)
            query = query.Where(predicate);

        if (orderBy is not null)
            query = descending ? query.OrderByDescending(orderBy) : query.OrderBy(orderBy);

        if (take is not null)
            query = query.Take(take.Value);

        return query;
    }
}
