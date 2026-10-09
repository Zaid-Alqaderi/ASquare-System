using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Profiles.Application;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseProfileDirectoryService(InternalSystemDbContext database) : IProfileDirectoryService
{
    public async Task<ProfileListResult> ListAsync(ProfileListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(query), "Page must be at least 1.");
        }

        if (query.PageSize is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(query), "Page size must be between 1 and 100.");
        }

        var search = ProfileFieldNormalization.CanonicalTrimToNull(query.Search);
        if (search is not null && ProfileFieldNormalization.UnicodeScalarCount(search) > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(query), "Search must not exceed 100 Unicode scalar values.");
        }

        var rows = BuildDirectoryQuery(query.DepartmentId, search);
        var totalCount = await rows.CountAsync(cancellationToken);
        var directoryRows = await rows
            .OrderBy(row => row.DisplayName)
            .ThenBy(row => row.EmployeeId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        // Gender.ToString() happens client-side (DirectoryRow is already materialized): EF can't translate the
        // nullable-enum-to-string conversion into SQL.
        var items = directoryRows
            .Select(row => new ProfileListItemDto(
                row.EmployeeId,
                row.Username,
                row.DisplayName,
                row.WorkEmail,
                row.DepartmentId == null
                    ? null
                    : new ProfileDepartmentDto(row.DepartmentId.Value, row.DepartmentCode!, row.DepartmentDisplayName!),
                row.JobTitle,
                row.ProfessionalBiography,
                row.WorkPhone,
                row.Gender?.ToString()))
            .ToList();

        return new ProfileListResult(query.Page, query.PageSize, totalCount, items);
    }

    public async Task<ProfileDetailDto?> GetActiveAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        var row = await BuildDirectoryQuery(departmentId: null, search: null)
            .Where(item => item.EmployeeId == employeeId)
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        return new ProfileDetailDto(
            row.EmployeeId,
            row.Username,
            row.DisplayName,
            row.WorkEmail,
            row.DepartmentId == null
                ? null
                : new ProfileDepartmentDto(row.DepartmentId.Value, row.DepartmentCode!, row.DepartmentDisplayName!),
            row.JobTitle,
            row.ProfessionalBiography,
            row.WorkPhone,
            row.RowVersion,
            row.Gender?.ToString());
    }

    public async Task<PublicProfileDto?> GetPublicByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        var row = await BuildDirectoryQuery(departmentId: null, search: null)
            .Where(item => item.Username == username)
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        return new PublicProfileDto(
            row.EmployeeId,
            row.Username,
            row.DisplayName,
            row.DepartmentId == null
                ? null
                : new ProfileDepartmentDto(row.DepartmentId.Value, row.DepartmentCode!, row.DepartmentDisplayName!),
            row.JobTitle,
            row.ProfessionalBiography,
            row.Gender?.ToString(),
            row.HiredAt.Year);
    }

    public Task<bool> IsActiveEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default) =>
        database.Employees.AsNoTracking().AnyAsync(
            employee => employee.Id == employeeId && employee.EmploymentStatus == EmploymentStatus.Active,
            cancellationToken);

    private IQueryable<DirectoryRow> BuildDirectoryQuery(Guid? departmentId, string? search)
    {
        var activeMemberships = database.EmployeeDepartmentMemberships.AsNoTracking()
            .Where(membership => membership.EndedAt == null);
        var activeJobs = database.EmployeeJobAssignments.AsNoTracking()
            .Where(assignment => assignment.EndedAt == null);

        // Project through a flat select of entity fields (not a constructed DTO) so OrderBy/ILike translate.
        var query =
            from employee in database.Employees.AsNoTracking()
            where employee.EmploymentStatus == EmploymentStatus.Active
            join profile in database.EmployeeProfiles.AsNoTracking()
                on employee.Id equals profile.EmployeeId
            join membership in activeMemberships
                on employee.Id equals membership.EmployeeId into membershipGroup
            from membership in membershipGroup.DefaultIfEmpty()
            join department in database.Departments.AsNoTracking()
                on membership.DepartmentId equals department.Id into departmentGroup
            from department in departmentGroup.DefaultIfEmpty()
            join job in activeJobs
                on employee.Id equals job.EmployeeId into jobGroup
            from job in jobGroup.DefaultIfEmpty()
            select new DirectoryRow
            {
                EmployeeId = employee.Id,
                Username = employee.Username,
                DisplayName = employee.DisplayName,
                WorkEmail = employee.WorkEmail,
                DepartmentId = department != null ? department.Id : null,
                DepartmentCode = department != null ? department.Code : null,
                DepartmentDisplayName = department != null ? department.DisplayName : null,
                JobTitle = job != null ? job.JobTitle : null,
                ProfessionalBiography = profile.ProfessionalBiography,
                WorkPhone = profile.WorkPhone,
                RowVersion = profile.RowVersion,
                Gender = employee.Gender,
                HiredAt = employee.HiredAt,
            };

        if (departmentId is not null)
        {
            query = query.Where(row => row.DepartmentId == departmentId);
        }

        if (search is not null)
        {
            var pattern = "%" + ProfileFieldNormalization.EscapeIlikePattern(search) + "%";
            query = query.Where(row => EF.Functions.ILike(row.DisplayName, pattern, "\\"));
        }

        return query;
    }

    private sealed class DirectoryRow
    {
        public Guid EmployeeId { get; init; }
        public string Username { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string WorkEmail { get; init; } = string.Empty;
        public Guid? DepartmentId { get; init; }
        public string? DepartmentCode { get; init; }
        public string? DepartmentDisplayName { get; init; }
        public string? JobTitle { get; init; }
        public string? ProfessionalBiography { get; init; }
        public string? WorkPhone { get; init; }
        public Guid RowVersion { get; init; }
        public Gender? Gender { get; init; }
        public DateTimeOffset HiredAt { get; init; }
    }
}
