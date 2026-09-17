using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace A.Square.InternalSystem.Persistence.Abstractions;

/// <summary>
/// Module-facing session contract. Feature modules can persist owned tables without
/// referencing the central writable persistence assembly or creating another context.
/// </summary>
public interface IInternalSystemDbSession
{
    DbSet<TEntity> Set<TEntity>() where TEntity : class;
    EntityEntry<TEntity> Add<TEntity>(TEntity entity) where TEntity : class;
    EntityEntry Add(object entity);
    ChangeTracker ChangeTracker { get; }
    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
