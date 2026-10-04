namespace A.Square.InternalSystem.Persistence.Abstractions;

public static class RowVersionExtensions
{
    /// <summary>
    /// Bumps an aggregate's row version even when none of its own columns changed (D-033: row versions are Guids that
    /// the DbContext rewrites on every save of an added or modified aggregate). Used where a row version is the lock that
    /// serializes concurrent writers of a larger aggregate: a competing writer that read the old version fails with a
    /// concurrency conflict.
    /// </summary>
    public static void TouchRowVersion(this IInternalSystemDbSession db, object entity)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(entity);
        db.ChangeTracker.Entries()
            .Single(entry => ReferenceEquals(entry.Entity, entity))
            .Property("RowVersion")
            .IsModified = true;
    }
}
