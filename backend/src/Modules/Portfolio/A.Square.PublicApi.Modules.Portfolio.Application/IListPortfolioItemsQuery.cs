namespace A.Square.PublicApi.Modules.Portfolio.Application;

public interface IListPortfolioItemsQuery
{
    Task<PortfolioPageDto?> ExecuteAsync(
        string? departmentSlug,
        bool? featured,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
