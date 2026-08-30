namespace A.Square.PublicApi.Modules.Careers.Application;

public interface IGetCareerOpportunityBySlugQuery
{
    Task<CareerOpportunityDetailDto?> ExecuteAsync(
        string slug,
        CancellationToken cancellationToken);
}
