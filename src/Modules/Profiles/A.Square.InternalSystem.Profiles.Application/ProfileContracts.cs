namespace A.Square.InternalSystem.Profiles.Application;

public sealed record ProfileDepartmentDto(Guid Id, string Code, string DisplayName);

/// <param name="WorkEmail">Null when the viewer isn't authorized to see this employee's contact info - see <c>ProfileAuthorization.CanViewContactInfo</c>.</param>
/// <param name="WorkPhone">Null either because it was never recorded, or because the viewer isn't authorized to see it - see <c>ProfileAuthorization.CanViewContactInfo</c>.</param>
public sealed record ProfileListItemDto(
    Guid EmployeeId,
    string Username,
    string DisplayName,
    string? WorkEmail,
    ProfileDepartmentDto? Department,
    string? JobTitle,
    string? ProfessionalBiography,
    string? WorkPhone,
    /// <summary>"Female" or "Male"; null when the employee's gender was never recorded. Used by the frontend to pick a default avatar.</summary>
    string? Gender);

/// <param name="WorkEmail">Null when the viewer isn't authorized to see this employee's contact info - see <c>ProfileAuthorization.CanViewContactInfo</c>.</param>
/// <param name="WorkPhone">Null either because it was never recorded, or because the viewer isn't authorized to see it - see <c>ProfileAuthorization.CanViewContactInfo</c>.</param>
public sealed record ProfileDetailDto(
    Guid EmployeeId,
    string Username,
    string DisplayName,
    string? WorkEmail,
    ProfileDepartmentDto? Department,
    string? JobTitle,
    string? ProfessionalBiography,
    string? WorkPhone,
    Guid RowVersion,
    string? Gender);

/// <summary>
/// The subset of a colleague's profile any authenticated employee may see at the public profile route
/// (<c>app.a-square.org/{username}</c>). Deliberately excludes <c>WorkEmail</c>, <c>WorkPhone</c>, <c>RowVersion</c>,
/// and any audit/activity data — see <see cref="IProfileDirectoryService.GetPublicByUsernameAsync"/>.
/// </summary>
public sealed record PublicProfileDto(
    Guid EmployeeId,
    string Username,
    string DisplayName,
    ProfileDepartmentDto? Department,
    string? JobTitle,
    string? ProfessionalBiography,
    string? Gender,
    /// <summary>Hire year only — never the exact HiredAt/ActivatedAt/DeactivatedAt timestamps.</summary>
    int? HireYear);

public sealed record ProfileListResult(int Page, int PageSize, int TotalCount, IReadOnlyList<ProfileListItemDto> Items);

public sealed record ProfileListQuery(int Page, int PageSize, Guid? DepartmentId, string? Search);

public static class ProfilesAuditCodes
{
    public const string ModuleCode = "Profiles";
    public const string ResourceType = "EmployeeProfile";
    public const string ProfileSelfUpdated = "ProfileSelfUpdated";
    public const string ProfileCeoUpdated = "ProfileCeoUpdated";
    public const string ProfileUpdateDenied = "ProfileUpdateDenied";
    public const int SnapshotSchemaVersion = 1;
}

public interface IEmployeeProfileProvisioningService
{
    /// <summary>
    /// Creates exactly one empty profile for a newly created employee inside the caller's ambient unit of work.
    /// </summary>
    Task ProvisionEmptyProfileAsync(Guid employeeId, CancellationToken cancellationToken = default);
}

public interface IProfileDirectoryService
{
    Task<ProfileListResult> ListAsync(ProfileListQuery query, CancellationToken cancellationToken = default);

    Task<ProfileDetailDto?> GetActiveAsync(Guid employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks up an active employee's public-safe profile by their immutable username slug, for the
    /// <c>app.a-square.org/{username}</c> route. Null when no active employee has that username.
    /// </summary>
    Task<PublicProfileDto?> GetPublicByUsernameAsync(string username, CancellationToken cancellationToken = default);

    /// <summary>
    /// True when the employee exists and is Active. Used for avatar visibility — an uploaded picture must still
    /// be readable even when the employee has no <c>employee_profiles</c> row yet.
    /// </summary>
    Task<bool> IsActiveEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default);
}

public interface IProfileUpdateService
{
    Task<ProfileUpdateResult> UpdateSelfAsync(
        Guid callerEmployeeId,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken = default);

    Task<ProfileUpdateResult> UpdateAsCeoAsync(
        Guid callerEmployeeId,
        Guid targetEmployeeId,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists ProfileUpdateDenied for an authenticated active non-CEO cross-edit attempt.
    /// Does not load or claim that the opaque resource id exists.
    /// </summary>
    Task<ProfileUpdateResult> RecordUnauthorizedCrossEditAsync(
        Guid actorEmployeeId,
        Guid opaqueResourceId,
        CancellationToken cancellationToken = default);
}

public abstract record ProfileUpdateResult
{
    public sealed record Success(ProfileDetailDto Profile) : ProfileUpdateResult;
    public sealed record NoOp(ProfileDetailDto Profile) : ProfileUpdateResult;
    public sealed record ValidationFailed(string Detail) : ProfileUpdateResult;
    public sealed record NotFound : ProfileUpdateResult;
    public sealed record ConcurrencyConflict : ProfileUpdateResult;
    public sealed record Denied : ProfileUpdateResult;
}
