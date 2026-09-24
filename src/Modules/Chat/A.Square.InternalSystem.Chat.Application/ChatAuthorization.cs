namespace A.Square.InternalSystem.Chat.Application;

/// <summary>
/// Chat authorization constants used by ASP.NET policies. The <c>Chat.Use</c> policy is satisfied by any
/// Active employee (D-028, D-030); there is no Chat permission or role.
/// </summary>
public static class ChatAuthorization
{
    public const string Use = "Chat.Use";
}

/// <summary>
/// Minimal staff-directory role label retained for Chat persistence mapping.
/// Not an authorization model: authorization is Organization role codes (D-028).
/// </summary>
public enum ChatStaffBusinessRole
{
    Employee = 1,
    Head = 2,
    GlobalAdministrator = 3,
    ChiefExecutiveOfficer = 4,
}

public interface IStaffDirectory
{
    ValueTask<StaffDirectoryEntry?> FindActiveAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffDirectoryEntry>> ListActiveAsync(
        CancellationToken cancellationToken = default);
}

public sealed class StaffDirectoryEntry
{
    private StaffDirectoryEntry(
        Guid employeeId,
        string displayName,
        ChatStaffBusinessRole businessRole,
        IReadOnlySet<Guid> departmentIds,
        bool isAdministrationCommitteeMember)
    {
        EmployeeId = employeeId;
        DisplayName = displayName;
        BusinessRole = businessRole;
        DepartmentIds = departmentIds;
        IsAdministrationCommitteeMember = isAdministrationCommitteeMember;
    }

    public Guid EmployeeId { get; }

    public string DisplayName { get; }

    public ChatStaffBusinessRole BusinessRole { get; }

    public IReadOnlySet<Guid> DepartmentIds { get; }

    public bool IsAdministrationCommitteeMember { get; }

    public static bool TryCreate(
        Guid employeeId,
        string displayName,
        ChatStaffBusinessRole businessRole,
        IEnumerable<Guid> departmentIds,
        out StaffDirectoryEntry? entry,
        bool isAdministrationCommitteeMember = false)
    {
        ArgumentNullException.ThrowIfNull(departmentIds);

        var departments = departmentIds.ToHashSet();
        var valid = employeeId != Guid.Empty
            && !string.IsNullOrWhiteSpace(displayName)
            && displayName.Length <= 256
            && !displayName.Any(char.IsControl)
            && Enum.IsDefined(businessRole)
            && departments.All(id => id != Guid.Empty);

        entry = valid
            ? new StaffDirectoryEntry(
                employeeId,
                displayName,
                businessRole,
                departments,
                isAdministrationCommitteeMember)
            : null;
        return valid;
    }

    public static StaffDirectoryEntry CreateFromPersistence(
        Guid employeeId,
        string displayName,
        ChatStaffBusinessRole businessRole,
        IEnumerable<Guid> departmentIds,
        bool isAdministrationCommitteeMember)
    {
        if (!TryCreate(
                employeeId,
                displayName,
                businessRole,
                departmentIds,
                out var entry,
                isAdministrationCommitteeMember))
        {
            throw new InvalidOperationException("The persisted staff directory row is invalid.");
        }

        return entry!;
    }
}
