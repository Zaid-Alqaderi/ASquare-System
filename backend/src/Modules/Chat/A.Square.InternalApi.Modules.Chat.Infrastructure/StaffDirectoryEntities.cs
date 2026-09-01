namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

internal sealed class StaffDirectoryEntryEntity
{
    public Guid TenantId { get; set; }

    public Guid ObjectId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string BusinessRole { get; set; } = string.Empty;

    public Guid[] DepartmentIds { get; set; } = [];

    public bool IsAdministrationCommitteeMember { get; set; }

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
