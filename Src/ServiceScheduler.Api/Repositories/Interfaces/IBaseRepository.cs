using System.Linq.Expressions;

namespace ServiceScheduler.Api.Repositories.Interfaces;

/// <summary>Base contract every entity repository inherits; call sites depend on a named repository, not this one.
/// Read methods return untracked entities; <see cref="GetByIdAsync"/> loads a tracked one for updates, then <see cref="SaveChangesAsync"/>.</summary>
public interface IBaseRepository<T> where T : class
{
    /// <summary>Loads a tracked entity by primary key (use for updates/deletes).</summary>
    Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default);

    /// <summary>Read-only list with optional filter, ordering, and limit.</summary>
    Task<List<T>> ListAsync(
        Expression<Func<T, bool>>? predicate = null,
        Expression<Func<T, object>>? orderBy = null,
        bool descending = false,
        int? take = null,
        CancellationToken cancellationToken = default);

    /// <summary>Read-only list projected to <typeparamref name="TResult"/>; the selector becomes the SQL SELECT, so only
    /// its columns leave the database. Prefer it over <see cref="ListAsync"/> when a DTO or a few columns will do.</summary>
    Task<List<TResult>> SelectAsync<TResult>(
        Expression<Func<T, TResult>> selector,
        Expression<Func<T, bool>>? predicate = null,
        Expression<Func<T, object>>? orderBy = null,
        bool descending = false,
        int? take = null,
        CancellationToken cancellationToken = default);

    /// <summary>Single projected result, or null when nothing matches.</summary>
    Task<TResult?> SelectFirstOrDefaultAsync<TResult>(
        Expression<Func<T, TResult>> selector,
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);

    Task AddAsync(T entity, CancellationToken cancellationToken = default);

    void Remove(T entity);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Escape hatch for queries the generic surface can't express (multi-key ordering,
    /// projections, joins). Returns an untracked queryable.</summary>
    IQueryable<T> Query();
}
