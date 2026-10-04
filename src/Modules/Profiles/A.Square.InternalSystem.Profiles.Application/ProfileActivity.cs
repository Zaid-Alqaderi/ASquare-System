namespace A.Square.InternalSystem.Profiles.Application;

/// <summary>
/// One thing the employee did, from Shared Audit. Only these fields leave the service: the before/after snapshots
/// hold module data and are never part of a personal activity feed.
/// </summary>
public sealed record ProfileActivityItemDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string ModuleCode,
    string ActionCode,
    string ResourceType,
    Guid? ResourceId);

public sealed record ProfileActivityResult(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<ProfileActivityItemDto> Items);

public static class ProfileActivityPaging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;
}

public interface IProfileActivityService
{
    /// <summary>The employee's own succeeded actions, newest first. Denied attempts are not part of the feed.</summary>
    Task<ProfileActivityResult> ListForEmployeeAsync(
        Guid employeeId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
