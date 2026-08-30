namespace A.Square.PublicApi.Modules.Careers.Application;

public interface IListCareerOpportunitiesQuery
{
    Task<CareerOpportunityPageDto?> ExecuteAsync(
        string? departmentSlug,
        string? engagementType,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
