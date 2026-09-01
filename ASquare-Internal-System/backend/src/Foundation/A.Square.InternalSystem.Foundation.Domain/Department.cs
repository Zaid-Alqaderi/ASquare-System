namespace A.Square.InternalSystem.Foundation.Domain;

/// <summary>
/// Minimal department foundation required for database-derived task scope.
/// Employment Portal owns department lifecycle.
/// </summary>
public sealed class Department
{
    private Department()
    {
    }

    public Department(
        Guid id,
        string code,
        string displayName,
        bool isActive,
        DateTimeOffset createdAt)
    {
        Id = id;
        Code = code;
        DisplayName = displayName;
        IsActive = isActive;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = null!;

    public string DisplayName { get; private set; } = null!;

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }
}
