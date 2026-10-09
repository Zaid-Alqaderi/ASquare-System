using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.Leave.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// The reusable availability capability (spec §16): other modules' employee-selection UIs call this (today, the
/// frontend calls the Leave module's <c>/api/v1/leave/availability</c> endpoint, which delegates here) instead of
/// duplicating vacation state.
/// </summary>
public sealed class DatabaseLeaveAvailabilityQueryService(InternalSystemDbContext database) : ILeaveAvailabilityQueryService
{
    public async Task<LeaveAvailabilityResult> GetAvailabilityAsync(
        IReadOnlyCollection<Guid> employeeIds,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (employeeIds.Count == 0)
        {
            return new LeaveAvailabilityResult([]);
        }

        var ids = employeeIds.Distinct().ToArray();
        var approved = await database.LeaveRequests.AsNoTracking()
            .Where(request =>
                ids.Contains(request.EmployeeId) &&
                request.Status == LeaveRequestStatuses.Approved &&
                request.StartDate <= date &&
                date <= request.EndDate)
            .Select(request => new { request.EmployeeId, request.EndDate })
            .ToListAsync(cancellationToken);

        var latestEndDateByEmployee = approved
            .GroupBy(row => row.EmployeeId)
            .ToDictionary(group => group.Key, group => group.Max(row => row.EndDate));

        var entries = ids
            .Select(employeeId => latestEndDateByEmployee.TryGetValue(employeeId, out var endDate)
                ? new LeaveAvailabilityEntryDto(employeeId, true, endDate)
                : new LeaveAvailabilityEntryDto(employeeId, false, null))
            .ToArray();

        return new LeaveAvailabilityResult(entries);
    }
}
