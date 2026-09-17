using A.Square.InternalSystem.Careers.Application.Contracts;
using A.Square.InternalSystem.Careers.Application.Ports;

namespace A.Square.InternalSystem.Careers.Application.Opportunities.ListCareerOpportunities;

public interface IListCareerOpportunities
{
    Task<CareerOpportunityPageDto> ExecuteAsync(int page, int pageSize, CancellationToken cancellationToken);
}

public sealed class ListCareerOpportunitiesHandler(IPublishedCareerOpportunityQueries queries)
    : IListCareerOpportunities
{
    public Task<CareerOpportunityPageDto> ExecuteAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken) =>
        queries.ListOpenAsync(page, pageSize, cancellationToken);
}
