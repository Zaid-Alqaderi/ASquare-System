namespace A.Square.InternalSystem.Modules.Employment.Domain;

public sealed class OrganizationalGroup
{
    private OrganizationalGroup()
    {
    }

    public OrganizationalGroup(Guid id, string code, string displayName, bool isActive, DateTimeOffset createdAt)
    {
        Id = id;
        Code = code;
        DisplayName = displayName;
        IsActive = isActive;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = null!;

    public string DisplayName { get; private set; } = null!;

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
