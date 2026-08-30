namespace A.Square.PublicApi.Modules.CompanyContent.Application;

public interface IGetSiteProfileQuery
{
    Task<SiteProfileDto?> ExecuteAsync(
        CancellationToken cancellationToken);
}
