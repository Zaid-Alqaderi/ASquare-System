using A.Square.InternalSystem.Careers.Application.Contracts;

namespace A.Square.InternalSystem.Careers.Application.Ports;

public interface IPublishedCareerOpportunityQueries
{
    Task<CareerOpportunityPageDto> ListOpenAsync(int page, int pageSize, CancellationToken cancellationToken);

    Task<CareerOpportunityDetailDto?> GetOpenBySlugAsync(string slug, CancellationToken cancellationToken);
}
