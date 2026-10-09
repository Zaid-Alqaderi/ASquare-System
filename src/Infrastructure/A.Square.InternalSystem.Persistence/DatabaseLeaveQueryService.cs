using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.Leave.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseLeaveQueryService(InternalSystemDbContext database) : ILeaveQueryService
{
    public async Task<LeaveListResult> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        LeaveListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!LeaveFieldNormalization.TryGetSkipOffset(query.Page, query.PageSize, out var skip, out _))
        {
            return new LeaveListResult([], query.Page, query.PageSize, 0);
        }

        IReadOnlyList<LeaveRequest> candidates;
        if (query.Scope == "mine")
        {
            var mine = await database.LeaveRequests.AsNoTracking()
                .Include(request => request.ApprovalSteps)
                .Where(request => request.EmployeeId == caller.EmployeeId)
                .OrderByDescending(request => request.CreatedAt)
                .ToListAsync(cancellationToken);
            candidates = mine;
        }
        else if (query.Scope == "all" && (LeaveAuthorization.IsCeo(caller) || LeaveAuthorization.IsGlobalAdministration(caller)))
        {
            var all = await database.LeaveRequests.AsNoTracking()
                .Include(request => request.ApprovalSteps)
                .OrderByDescending(request => request.CreatedAt)
                .ToListAsync(cancellationToken);
            candidates = all;
        }
        else if (query.Scope == "pendingApproval")
        {
            var isCeo = LeaveAuthorization.IsCeo(caller);
            var isGlobalAdministration = LeaveAuthorization.IsGlobalAdministration(caller);
            var hodDepartmentIds = caller.Roles
                .Where(role => string.Equals(role.RoleCode, "HeadOfDepartment", StringComparison.Ordinal) && role.ScopeDepartmentId is not null)
                .Select(role => role.ScopeDepartmentId!.Value)
                .ToHashSet();

            var open = await database.LeaveRequests.AsNoTracking()
                .Include(request => request.ApprovalSteps)
                .Where(request =>
                    request.Status == LeaveRequestStatuses.PendingHod ||
                    request.Status == LeaveRequestStatuses.PendingAdministration ||
                    request.Status == LeaveRequestStatuses.PendingCeo)
                .OrderByDescending(request => request.CreatedAt)
                .ToListAsync(cancellationToken);

            candidates = open
                .Where(request => request.EmployeeId != caller.EmployeeId)
                .Where(request => request.Status switch
                {
                    LeaveRequestStatuses.PendingHod => request.DepartmentId is Guid departmentId && hodDepartmentIds.Contains(departmentId),
                    LeaveRequestStatuses.PendingAdministration => isGlobalAdministration || isCeo,
                    LeaveRequestStatuses.PendingCeo => isCeo,
                    _ => false,
                })
                .ToList();
        }
        else
        {
            var mine = await database.LeaveRequests.AsNoTracking()
                .Include(request => request.ApprovalSteps)
                .Where(request => request.EmployeeId == caller.EmployeeId)
                .OrderByDescending(request => request.CreatedAt)
                .ToListAsync(cancellationToken);
            candidates = mine;
        }

        var totalCount = candidates.Count;
        var items = candidates
            .Skip(skip)
            .Take(query.PageSize)
            .Select(LeaveMapping.MapSummary)
            .ToArray();

        return new LeaveListResult(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<LeaveGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid leaveRequestId,
        CancellationToken cancellationToken = default)
    {
        var request = await database.LeaveRequests.AsNoTracking()
            .Include(item => item.ApprovalSteps)
            .SingleOrDefaultAsync(item => item.Id == leaveRequestId, cancellationToken);
        if (request is null || !LeaveAuthorization.CanView(caller, request.EmployeeId, request.DepartmentId))
        {
            return new LeaveGetResult.NotFound();
        }

        return new LeaveGetResult.Success(LeaveMapping.MapDetail(request, caller));
    }
}
