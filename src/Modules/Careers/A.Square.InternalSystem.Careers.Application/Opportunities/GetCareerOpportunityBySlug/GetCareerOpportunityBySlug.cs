using A.Square.InternalSystem.Careers.Application.Contracts;
using A.Square.InternalSystem.Careers.Application.Ports;

namespace A.Square.InternalSystem.Careers.Application.Opportunities.GetCareerOpportunityBySlug;

public interface IGetCareerOpportunityBySlug
{
    Task<CareerOpportunityDetailDto?> ExecuteAsync(string slug, CancellationToken cancellationToken);
}

public sealed class GetCareerOpportunityBySlugHandler(IPublishedCareerOpportunityQueries queries)
    : IGetCareerOpportunityBySlug
{
    public Task<CareerOpportunityDetailDto?> ExecuteAsync(string slug, CancellationToken cancellationToken) =>
        queries.GetOpenBySlugAsync(slug, cancellationToken);
}
