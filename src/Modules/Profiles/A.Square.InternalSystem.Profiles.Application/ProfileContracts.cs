namespace A.Square.InternalSystem.Profiles.Application;

public sealed record ProfileDepartmentDto(Guid Id, string Code, string DisplayName);

public sealed record ProfileListItemDto(
    Guid EmployeeId,
    string DisplayName,
    string WorkEmail,
    ProfileDepartmentDto? Department,
    string? JobTitle,
    string? ProfessionalBiography,
    string? WorkPhone,
    /// <summary>"Female" or "Male"; null when the employee's gender was never recorded. Used by the frontend to pick a default avatar.</summary>
    string? Gender);

public sealed record ProfileDetailDto(
    Guid EmployeeId,
    string DisplayName,
    string WorkEmail,
    ProfileDepartmentDto? Department,
    string? JobTitle,
    string? ProfessionalBiography,
    string? WorkPhone,
    Guid RowVersion,
    string? Gender);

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
