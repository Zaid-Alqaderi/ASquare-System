using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Chat.Infrastructure;

/// <summary>
/// Reads the shared Organization/Employment foundation directly. Chat does not
/// maintain a provider-keyed staff projection or copy external identity data.
/// </summary>
internal sealed class EmployeeStaffDirectory(IInternalSystemDbSession db) : IStaffDirectory
{
    public async ValueTask<StaffDirectoryEntry?> FindActiveAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var employee = await db.Set<Employee>()
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == employeeId && candidate.EmploymentStatus == EmploymentStatus.Active, cancellationToken);
        return employee is null
            ? null
            : StaffDirectoryEntry.CreateFromPersistence(
                employee.Id,
                employee.DisplayName,
                ChatStaffBusinessRole.Employee,
                [],
                false);
    }

    public async Task<IReadOnlyList<StaffDirectoryEntry>> ListActiveAsync(CancellationToken cancellationToken = default)
    {
        var employees = await db.Set<Employee>()
            .AsNoTracking()
            .Where(employee => employee.EmploymentStatus == EmploymentStatus.Active)
            .OrderBy(employee => employee.DisplayName)
            .ThenBy(employee => employee.Id)
            .ToListAsync(cancellationToken);
        return employees
            .Select(employee => StaffDirectoryEntry.CreateFromPersistence(
                employee.Id,
                employee.DisplayName,
                ChatStaffBusinessRole.Employee,
                [],
                false))
            .ToArray();
    }
}

internal sealed class EmployeeStaffDirectoryQuery(IInternalSystemDbSession db) : IStaffDirectoryQuery
{
    public async Task<ChatOperationResult<StaffDirectoryPageDto>> SearchAsync(
        StaffDirectorySearchQuery query,
        CancellationToken cancellationToken = default)
    {
        var rows = db.Set<Employee>()
            .AsNoTracking()
            .Where(employee => employee.EmploymentStatus == EmploymentStatus.Active);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLikePattern(query.Search.Trim())}%";
            rows = rows.Where(employee => EF.Functions.ILike(employee.DisplayName, pattern, "\\"));
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var items = await rows
            .OrderBy(employee => employee.DisplayName)
            .ThenBy(employee => employee.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(employee => new StaffDirectoryUserDto(employee.Id, employee.DisplayName))
            .ToArrayAsync(cancellationToken);

        var totalPages = totalCount == 0 ? 0 : (totalCount + query.PageSize - 1) / query.PageSize;
        return ChatOperationResult<StaffDirectoryPageDto>.Success(
            new StaffDirectoryPageDto(items, query.Page, query.PageSize, totalCount, totalPages));
    }

    private static string EscapeLikePattern(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
