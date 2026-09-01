namespace A.Square.InternalSystem.Foundation.Domain;

public sealed class Role
{
    private Role()
    {
    }

    public Role(Guid id, string code, string displayName)
    {
        Id = id;
        Code = code;
        DisplayName = displayName;
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = null!;

    public string DisplayName { get; private set; } = null!;
}
