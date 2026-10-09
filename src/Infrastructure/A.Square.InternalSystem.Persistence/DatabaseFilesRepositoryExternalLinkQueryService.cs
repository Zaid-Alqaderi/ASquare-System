using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseFilesRepositoryExternalLinkQueryService(InternalSystemDbContext database)
    : IFilesRepositoryExternalLinkQueryService
{
    public async Task<RepositoryExternalLinkListResult> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryExternalLinkListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!FilesRepositoryAuthorization.CanViewCompanyWide(caller))
        {
            return new RepositoryExternalLinkListResult([], query.Page, query.PageSize, 0);
        }

        var links = await database.RepositoryExternalLinks
            .AsNoTracking()
            .OrderByDescending(link => link.UpdatedAt)
            .ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);

        var visible = links
            .Where(link =>
                FilesRepositoryAuthorization.CanAccessChannel(caller, link) &&
                FilesRepositoryAuthorization.MatchesLinkListArchiveRule(caller, link, query.IncludeArchived))
            .ToArray();

        var totalCount = visible.Length;
        var pageItems = visible
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(FilesRepositoryMapping.MapLink)
            .ToArray();

        return new RepositoryExternalLinkListResult(pageItems, query.Page, query.PageSize, totalCount);
    }
}
