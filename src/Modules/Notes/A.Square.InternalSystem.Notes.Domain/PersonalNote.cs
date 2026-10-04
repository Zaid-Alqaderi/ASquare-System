using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Notes.Domain;

public sealed class PersonalNote : IOptimisticallyConcurrent
{
    private PersonalNote() { }
    public PersonalNote(Guid id, Guid ownerEmployeeId, string title, string body, DateTimeOffset now, Guid rowVersion)
    {
        if (id == Guid.Empty || ownerEmployeeId == Guid.Empty || rowVersion == Guid.Empty)
            throw new ArgumentException("Note identifiers must be non-empty.");
        Id = id;
        OwnerEmployeeId = ownerEmployeeId;
        Title = title;
        Body = body;
        CreatedAt = now;
        UpdatedAt = now;
        RowVersion = rowVersion;
    }
    public Guid Id { get; private set; }
    public Guid OwnerEmployeeId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Body { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }
    public Guid RowVersion { get; set; }
    public bool IsArchived => ArchivedAt is not null;
    public void Edit(string title, string body, DateTimeOffset now)
    {
        if (IsArchived) throw new InvalidOperationException("An archived note must be restored before editing.");
        Title = title;
        Body = body;
        UpdatedAt = now;
    }
    public bool Archive(DateTimeOffset now)
    {
        if (IsArchived) return false;
        ArchivedAt = now;
        UpdatedAt = now;
        return true;
    }
    public bool Restore(DateTimeOffset now)
    {
        if (!IsArchived) return false;
        ArchivedAt = null;
        UpdatedAt = now;
        return true;
    }
}
