using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Organization.Infrastructure.EmploymentPortal;

public static class EmploymentPortalMapping
{
    public static async Task<EmploymentPortalDetail?> LoadDetailAsync(
        IInternalSystemDbSession database,
        IEmployeeCredentialQueryService identityCredentials,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var employee = await database.Set<Employee>().AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == employeeId, cancellationToken);
        if (employee is null)
        {
            return null;
        }

        var jobs = await database.Set<EmployeeJobAssignment>().AsNoTracking()
            .Where(job => job.EmployeeId == employeeId)
            .OrderByDescending(job => job.StartedAt)
            .ThenBy(job => job.Id)
            .ToListAsync(cancellationToken);

        var departments = await (
            from membership in database.Set<EmployeeDepartmentMembership>().AsNoTracking()
            join department in database.Set<Department>().AsNoTracking() on membership.DepartmentId equals department.Id into deptJoin
            from department in deptJoin.DefaultIfEmpty()
            where membership.EmployeeId == employeeId
            orderby membership.StartedAt descending, membership.Id
            select new { membership, department }).ToListAsync(cancellationToken);

        var roles = await (
            from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
            join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
            where assignment.EmployeeId == employeeId
            orderby assignment.StartedAt descending, assignment.Id
            select new { assignment, role }).ToListAsync(cancellationToken);

        var committees = await (
            from membership in database.Set<OrganizationalGroupMembership>().AsNoTracking()
            join groupEntity in database.Set<OrganizationalGroup>().AsNoTracking()
                on membership.OrganizationalGroupId equals groupEntity.Id into groupJoin
            from groupEntity in groupJoin.DefaultIfEmpty()
            where membership.EmployeeId == employeeId
            orderby membership.StartedAt descending, membership.Id
            select new { membership, groupEntity }).ToListAsync(cancellationToken);

        var statusHistory = await database.Set<EmployeeStatusHistory>().AsNoTracking()
            .Where(history => history.EmployeeId == employeeId)
            .OrderByDescending(history => history.ChangedAt)
            .ThenBy(history => history.Id)
            .ToListAsync(cancellationToken);

        var changeSets = await database.Set<EmploymentChangeSet>().AsNoTracking()
            .Where(changeSet => changeSet.TargetEmployeeId == employeeId)
            .OrderByDescending(changeSet => changeSet.PerformedAt)
            .ThenBy(changeSet => changeSet.Id)
            .ToListAsync(cancellationToken);

        var strikes = await database.Set<EmployeeStrike>().AsNoTracking()
            .Where(strike => strike.EmployeeId == employeeId && strike.RemovedAt == null)
            .OrderByDescending(strike => strike.IssuedAt)
            .ThenBy(strike => strike.Id)
            .ToListAsync(cancellationToken);

        var hasCredential = await identityCredentials.HasActiveCredentialAsync(employeeId, cancellationToken);

        var jobDtos = jobs.Select(MapJob).ToArray();
        var departmentDtos = departments.Select(item => MapDepartment(item.membership, item.department)).ToArray();
        var roleDtos = roles.Select(item => MapRole(item.assignment, item.role)).ToArray();
        var committeeDtos = committees.Select(item => MapCommittee(item.membership, item.groupEntity)).ToArray();

        return new EmploymentPortalDetail(
            employee.Id,
            employee.EmployeeNumber,
            employee.DisplayName,
            employee.WorkEmail,
            employee.Gender?.ToString() ?? string.Empty,
            employee.EmploymentStatus.ToString(),
            employee.HiredAt,
            employee.ActivatedAt,
            employee.DeactivatedAt,
            employee.CreatedByEmployeeId,
            employee.CreatedAt,
            employee.UpdatedAt,
            employee.RowVersion,
            hasCredential,
            jobDtos.FirstOrDefault(job => job.EndedAt is null),
            departmentDtos.FirstOrDefault(membership => membership.EndedAt is null),
            jobDtos,
            departmentDtos,
            roleDtos,
            committeeDtos,
            statusHistory.Select(MapStatus).ToArray(),
            changeSets.Select(MapChangeSet).ToArray(),
            strikes.Select(MapStrike).ToArray());
    }

    public static EmploymentPortalJobAssignmentDto MapJob(EmployeeJobAssignment job) =>
        new(
            job.Id,
            job.JobTitle,
            job.StartedAt,
            job.EndedAt,
            job.ChangeReason,
            job.AssignedByEmployeeId,
            job.CreatedAt);

    public static EmploymentPortalDepartmentMembershipDto MapDepartment(
        EmployeeDepartmentMembership membership,
        Department? department) =>
        new(
            membership.Id,
            membership.DepartmentId,
            department?.Code,
            department?.DisplayName,
            membership.StartedAt,
            membership.EndedAt,
            membership.AssignedByEmployeeId,
            membership.ChangeReason,
            membership.CreatedAt);

    public static EmploymentPortalRoleAssignmentDto MapRole(EmployeeRoleAssignment assignment, Role role) =>
        new(
            assignment.Id,
            assignment.RoleId,
            role.Code,
            role.DisplayName,
            assignment.ScopeDepartmentId,
            assignment.StartedAt,
            assignment.EndedAt,
            assignment.AssignedByEmployeeId,
            assignment.Reason,
            assignment.CreatedAt);

    public static EmploymentPortalCommitteeMembershipDto MapCommittee(
        OrganizationalGroupMembership membership,
        OrganizationalGroup? group) =>
        new(
            membership.Id,
            membership.OrganizationalGroupId,
            group?.Code,
            group?.DisplayName,
            membership.StartedAt,
            membership.EndedAt,
            membership.AssignedByEmployeeId,
            membership.Reason,
            membership.CreatedAt);

    public static EmploymentPortalStatusHistoryDto MapStatus(EmployeeStatusHistory history) =>
        new(
            history.Id,
            history.PreviousStatus.ToString(),
            history.NewStatus.ToString(),
            history.Reason,
            history.ChangedByEmployeeId,
            history.ChangedAt,
            history.OperationId);

    public static EmploymentPortalStrikeDto MapStrike(EmployeeStrike strike) =>
        new(strike.Id, strike.Reason, strike.IssuedByEmployeeId, strike.IssuedAt);

    public static EmploymentPortalChangeSetDto MapChangeSet(EmploymentChangeSet changeSet) =>
        new(
            changeSet.Id,
            changeSet.OperationType,
            changeSet.PerformedByEmployeeId,
            changeSet.Reason,
            changeSet.BeforeSnapshot,
            changeSet.AfterSnapshot,
            changeSet.CorrelationId,
            changeSet.PerformedAt);

    public static async Task<EmploymentAuditSnapshot> BuildSnapshotAsync(
        IInternalSystemDbSession database,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var employee = await database.Set<Employee>().AsNoTracking()
            .SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);

        var jobTitle = await database.Set<EmployeeJobAssignment>().AsNoTracking()
            .Where(job => job.EmployeeId == employeeId && job.EndedAt == null)
            .Select(job => job.JobTitle)
            .SingleOrDefaultAsync(cancellationToken);

        var departmentId = await database.Set<EmployeeDepartmentMembership>().AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Select(membership => (Guid?)membership.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);

        var roleCodes = await (
            from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
            join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
            where assignment.EmployeeId == employeeId && assignment.EndedAt == null
            orderby role.Code
            select role.Code).ToListAsync(cancellationToken);

        var groupIds = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .OrderBy(membership => membership.OrganizationalGroupId)
            .Select(membership => membership.OrganizationalGroupId)
            .ToListAsync(cancellationToken);

        return new EmploymentAuditSnapshot(
            EmployeeNumber: employee.EmployeeNumber,
            DisplayName: employee.DisplayName,
            WorkEmail: employee.WorkEmail,
            Gender: employee.Gender?.ToString(),
            EmploymentStatus: employee.EmploymentStatus.ToString(),
            HiredAt: employee.HiredAt,
            ActivatedAt: employee.ActivatedAt,
            DeactivatedAt: employee.DeactivatedAt,
            JobTitle: jobTitle,
            DepartmentId: departmentId,
            RoleCodes: roleCodes,
            OrganizationalGroupIds: groupIds);
    }

    public static EmploymentAuditSnapshot BuildSnapshotFromState(
        Employee employee,
        string? jobTitle,
        Guid? departmentId,
        IReadOnlyList<string> roleCodes,
        IReadOnlyList<Guid> organizationalGroupIds) =>
        new(
            EmployeeNumber: employee.EmployeeNumber,
            DisplayName: employee.DisplayName,
            WorkEmail: employee.WorkEmail,
            Gender: employee.Gender?.ToString(),
            EmploymentStatus: employee.EmploymentStatus.ToString(),
            HiredAt: employee.HiredAt,
            ActivatedAt: employee.ActivatedAt,
            DeactivatedAt: employee.DeactivatedAt,
            JobTitle: jobTitle,
            DepartmentId: departmentId,
            RoleCodes: roleCodes,
            OrganizationalGroupIds: organizationalGroupIds);
}
