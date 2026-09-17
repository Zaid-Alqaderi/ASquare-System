using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

internal sealed class EfStaffDirectoryQuery(InternalSystemDbContext db) : IStaffDirectoryQuery
{
    public async Task<ChatOperationResult<StaffDirectoryPageDto>> SearchAsync(
        StaffDirectorySearchQuery query,
        CancellationToken cancellationToken = default)
    {
        var rows = db.Set<StaffDirectoryEntryEntity>()
            .AsNoTracking()
            .Where(entry => entry.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLikePattern(query.Search.Trim())}%";
            rows = rows.Where(entry => EF.Functions.ILike(entry.DisplayName, pattern, "\\"));
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var items = await rows
            .OrderBy(entry => entry.DisplayName)
            .ThenBy(entry => entry.TenantId)
            .ThenBy(entry => entry.ObjectId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(entry => new StaffDirectoryUserDto(
                entry.TenantId,
                entry.ObjectId,
                entry.DisplayName))
            .ToArrayAsync(cancellationToken);

        var totalPages = totalCount == 0
            ? 0
            : (totalCount + query.PageSize - 1) / query.PageSize;
        return ChatOperationResult<StaffDirectoryPageDto>.Success(
            new StaffDirectoryPageDto(items, query.Page, query.PageSize, totalCount, totalPages));
    }

    private static string EscapeLikePattern(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
