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

public abstract record CareerOpportunityCreateResult
{
    public sealed record Success(PublishedCareerOpportunityDto Opportunity) : CareerOpportunityCreateResult;

    public sealed record ValidationFailed(string Detail) : CareerOpportunityCreateResult;

    public sealed record DepartmentUnavailable : CareerOpportunityCreateResult;

    public sealed record SlugConflict : CareerOpportunityCreateResult;

    public sealed record Denied : CareerOpportunityCreateResult;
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
}
