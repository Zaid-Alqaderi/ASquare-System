using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Careers.Application;

public sealed record CareerDepartmentOptionDto(Guid Id, string Name);

/// <summary>
/// UI guidance only. Creation is always authorized again against the current database-backed employee context.
/// </summary>
public sealed record CareerManagementCapabilitiesDto(
    bool CanCreate,
    bool CanManageAllDepartments,
    IReadOnlyList<CareerDepartmentOptionDto> Departments);

public sealed record PublishedCareerOpportunityDto(
    Guid Id,
    Guid DepartmentId,
    string DepartmentName,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset PublishedAt,
    DateTimeOffset? Deadline,
    int DisplayOrder,
    IReadOnlyList<string> Skills);

/// <summary>
/// Full detail for one opportunity, for the internal management surface. <see cref="CanManage"/> is UI guidance
/// only - every mutating call re-checks <see cref="CareerOpportunityAuthorization.CanManageDepartment"/> itself.
/// </summary>
public sealed record CareerOpportunityManagementDetailDto(
    Guid Id,
    Guid DepartmentId,
    string DepartmentName,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    string Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? Deadline,
    int DisplayOrder,
    IReadOnlyList<string> Skills,
    Guid RowVersion,
    bool CanManage);

public sealed record CreatePublishedCareerOpportunityDocument(
    Guid DepartmentId,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset? Deadline,
    int DisplayOrder,
    IReadOnlyList<string>? Skills);

public sealed record UpdatePublishedCareerOpportunityDocument(
    Guid RowVersion,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset? Deadline,
    int DisplayOrder,
    IReadOnlyList<string>? Skills);

public abstract record CareerOpportunityCreateResult
{
    public sealed record Success(PublishedCareerOpportunityDto Opportunity) : CareerOpportunityCreateResult;

    public sealed record ValidationFailed(string Detail) : CareerOpportunityCreateResult;

    public sealed record DepartmentUnavailable : CareerOpportunityCreateResult;

    public sealed record SlugConflict : CareerOpportunityCreateResult;

    public sealed record Denied : CareerOpportunityCreateResult;
}

public abstract record CareerOpportunityGetResult
{
    public sealed record Success(CareerOpportunityManagementDetailDto Opportunity) : CareerOpportunityGetResult;

    public sealed record NotFound : CareerOpportunityGetResult;
}

public abstract record CareerOpportunityUpdateResult
{
    public sealed record Success(CareerOpportunityManagementDetailDto Opportunity) : CareerOpportunityUpdateResult;

    public sealed record ValidationFailed(string Detail) : CareerOpportunityUpdateResult;

    public sealed record NotFound : CareerOpportunityUpdateResult;

    public sealed record Denied : CareerOpportunityUpdateResult;

    public sealed record SlugConflict : CareerOpportunityUpdateResult;

    public sealed record ConcurrencyConflict : CareerOpportunityUpdateResult;
}

public abstract record CareerOpportunityLifecycleResult
{
    public sealed record Success(CareerOpportunityManagementDetailDto Opportunity) : CareerOpportunityLifecycleResult;

    public sealed record NoOp(CareerOpportunityManagementDetailDto Opportunity) : CareerOpportunityLifecycleResult;

    public sealed record NotFound : CareerOpportunityLifecycleResult;

    public sealed record Denied : CareerOpportunityLifecycleResult;

    public sealed record ConcurrencyConflict : CareerOpportunityLifecycleResult;
}

public interface ICareerOpportunityManagementService
{
    Task<CareerManagementCapabilitiesDto> GetCapabilitiesAsync(
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken = default);

    Task<CareerOpportunityCreateResult> CreatePublishedAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid correlationId,
        CreatePublishedCareerOpportunityDocument document,
        CancellationToken cancellationToken = default);

    Task<CareerOpportunityGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid opportunityId,
        CancellationToken cancellationToken = default);

    Task<CareerOpportunityUpdateResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid opportunityId,
        UpdatePublishedCareerOpportunityDocument document,
        CancellationToken cancellationToken = default);

    Task<CareerOpportunityLifecycleResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid opportunityId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken = default);
}
