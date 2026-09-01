using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Application;
using A.Square.InternalSystem.Modules.Employment.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Employment.Infrastructure;

public sealed class EfEmploymentRepository : IEmploymentRepository
{
    private readonly InternalSystemDbContext _dbContext;

    public EfEmploymentRepository(InternalSystemDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<EmploymentEmployeeSnapshot>> ListAsync(CancellationToken cancellationToken)
    {
        var employees = await _dbContext.Employees
            .AsNoTracking()
            .OrderBy(employee => employee.EmployeeNumber)
            .ToListAsync(cancellationToken);
        return await BuildSnapshotsAsync(employees, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot?> GetAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var employee = await _dbContext.Employees
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken);
        if (employee is null)
        {
            return null;
        }

        return (await BuildSnapshotsAsync([employee], cancellationToken)).Single();
    }

    public Task<bool> HasActiveIdentityLinkAsync(Guid employeeId, CancellationToken cancellationToken) =>
        _dbContext.EmployeeIdentityLinks
            .AsNoTracking()
            .AnyAsync(link => link.EmployeeId == employeeId && link.UnlinkedAt == null, cancellationToken);

    public Task<bool> HasStatusOperationAsync(
        Guid employeeId,
        Guid operationId,
        CancellationToken cancellationToken) =>
        _dbContext.EmployeeStatusHistories
            .AsNoTracking()
            .AnyAsync(history => history.EmployeeId == employeeId && history.OperationId == operationId, cancellationToken);

    public async Task<IReadOnlyDictionary<string, Role>> GetRolesByCodeAsync(
        IReadOnlyCollection<string> roleCodes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(roleCodes);
        var codes = roleCodes.ToArray();
        var roles = await _dbContext.Roles
            .AsNoTracking()
            .Where(role => codes.Contains(role.Code))
            .ToListAsync(cancellationToken);
        return roles.ToDictionary(role => role.Code, StringComparer.OrdinalIgnoreCase);
    }

    public Task<bool> IsActiveDepartmentAsync(Guid departmentId, CancellationToken cancellationToken) =>
        _dbContext.Departments
            .AsNoTracking()
            .AnyAsync(department => department.Id == departmentId && department.IsActive, cancellationToken);

    public Task<bool> IsActiveOrganizationalGroupAsync(Guid organizationalGroupId, CancellationToken cancellationToken) =>
        _dbContext.OrganizationalGroups
            .AsNoTracking()
            .AnyAsync(group => group.Id == organizationalGroupId && group.IsActive, cancellationToken);

    public Task<bool> HasActiveCommitteeMembershipAsync(
        Guid employeeId,
        Guid organizationalGroupId,
        CancellationToken cancellationToken) =>
        _dbContext.OrganizationalGroupMemberships
            .AsNoTracking()
            .AnyAsync(membership =>
                membership.EmployeeId == employeeId
                && membership.OrganizationalGroupId == organizationalGroupId
                && membership.EndedAt == null,
                cancellationToken);

    public Task<bool> HasActiveCeoAsync(Guid excludingEmployeeId, CancellationToken cancellationToken) =>
        _dbContext.EmployeeRoleAssignments
            .AsNoTracking()
            .AnyAsync(assignment =>
                assignment.EmployeeId != excludingEmployeeId
                && assignment.EndedAt == null
                && assignment.Role.Code == EmploymentRoleCodes.ChiefExecutiveOfficer,
                cancellationToken);

    public Task<bool> HasActiveHeadForDepartmentAsync(
        Guid departmentId,
        Guid excludingEmployeeId,
        CancellationToken cancellationToken) =>
        _dbContext.EmployeeRoleAssignments
            .AsNoTracking()
            .AnyAsync(assignment =>
                assignment.EmployeeId != excludingEmployeeId
                && assignment.EndedAt == null
                && assignment.ScopeDepartmentId == departmentId
                && assignment.Role.Code == EmploymentRoleCodes.HeadOfDepartment,
                cancellationToken);

    public Task<int> CountActiveRoleAsync(string roleCode, CancellationToken cancellationToken) =>
        _dbContext.EmployeeRoleAssignments
            .AsNoTracking()
            .Where(assignment => assignment.EndedAt == null && assignment.Role.Code == roleCode)
            .CountAsync(cancellationToken);

    public async Task CreateAsync(
        Employee employee,
        EmployeeJobAssignment jobAssignment,
        EmployeeDepartmentMembership? departmentMembership,
        IReadOnlyCollection<EmployeeRoleAssignment> roleAssignments,
        EmploymentChangeSet changeSet,
        EmployeeStatusHistory statusHistory,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        _dbContext.Employees.Add(employee);
        _dbContext.EmployeeJobAssignments.Add(jobAssignment);
        if (departmentMembership is not null)
        {
            _dbContext.EmployeeDepartmentMemberships.Add(departmentMembership);
        }

        _dbContext.EmployeeRoleAssignments.AddRange(roleAssignments);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.EmployeeStatusHistories.Add(statusHistory);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task ActivateAsync(
        Guid employeeId,
        long expectedRowVersion,
        EmployeeStatusHistory statusHistory,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        employee.Activate(statusHistory.ChangedAt);
        _dbContext.EmployeeStatusHistories.Add(statusHistory);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task DeactivateAsync(
        Guid employeeId,
        long expectedRowVersion,
        DateTimeOffset changedAt,
        EmployeeStatusHistory statusHistory,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        employee.Deactivate(changedAt);

        var roles = await _dbContext.EmployeeRoleAssignments
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .Include(assignment => assignment.Role)
            .ToListAsync(cancellationToken);
        var department = await _dbContext.EmployeeDepartmentMemberships
            .SingleOrDefaultAsync(membership => membership.EmployeeId == employeeId && membership.EndedAt == null, cancellationToken);
        var job = await _dbContext.EmployeeJobAssignments
            .SingleOrDefaultAsync(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null, cancellationToken);
        var groups = await _dbContext.OrganizationalGroupMemberships
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var role in roles)
        {
            role.End(EndAt(changedAt, role.StartedAt));
        }

        department?.End(EndAt(changedAt, department.StartedAt));
        job?.End(EndAt(changedAt, job.StartedAt));
        foreach (var group in groups)
        {
            group.End(EndAt(changedAt, group.StartedAt));
        }

        _dbContext.EmployeeStatusHistories.Add(statusHistory);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task PromoteAsync(
        Guid employeeId,
        long expectedRowVersion,
        EmployeeJobAssignment newJobAssignment,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        var current = await _dbContext.EmployeeJobAssignments
            .SingleOrDefaultAsync(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null, cancellationToken);
        current?.End(EndAt(changedAt, current.StartedAt));
        _dbContext.EmployeeJobAssignments.Add(newJobAssignment);
        employee.Touch(changedAt);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task TransferAsync(
        Guid employeeId,
        long expectedRowVersion,
        EmployeeDepartmentMembership newMembership,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        var current = await _dbContext.EmployeeDepartmentMemberships
            .SingleOrDefaultAsync(membership => membership.EmployeeId == employeeId && membership.EndedAt == null, cancellationToken);
        if (current is not null)
        {
            current.End(EndAt(changedAt, current.StartedAt));
            var oldHeadRoles = await _dbContext.EmployeeRoleAssignments
                .Where(assignment =>
                    assignment.EmployeeId == employeeId
                    && assignment.EndedAt == null
                    && assignment.ScopeDepartmentId == current.DepartmentId)
                .Include(assignment => assignment.Role)
                .ToListAsync(cancellationToken);
            foreach (var role in oldHeadRoles.Where(role => role.Role.Code == EmploymentRoleCodes.HeadOfDepartment))
            {
                role.End(EndAt(changedAt, role.StartedAt));
            }
        }

        _dbContext.EmployeeDepartmentMemberships.Add(newMembership);
        employee.Touch(changedAt);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeDepartmentAsync(
        Guid employeeId,
        long expectedRowVersion,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        var current = await _dbContext.EmployeeDepartmentMemberships
            .SingleOrDefaultAsync(membership => membership.EmployeeId == employeeId && membership.EndedAt == null, cancellationToken)
            ?? throw new EmploymentNotFoundException();
        current.End(EndAt(changedAt, current.StartedAt));
        var headRoles = await _dbContext.EmployeeRoleAssignments
            .Where(assignment =>
                assignment.EmployeeId == employeeId
                && assignment.EndedAt == null
                && assignment.ScopeDepartmentId == current.DepartmentId)
            .Include(assignment => assignment.Role)
            .ToListAsync(cancellationToken);
        foreach (var role in headRoles.Where(role => role.Role.Code == EmploymentRoleCodes.HeadOfDepartment))
        {
            role.End(EndAt(changedAt, role.StartedAt));
        }

        employee.Touch(changedAt);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task AssignRoleAsync(
        Guid employeeId,
        long expectedRowVersion,
        EmployeeRoleAssignment roleAssignment,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        _dbContext.EmployeeRoleAssignments.Add(roleAssignment);
        employee.Touch(changeSet.PerformedAt);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeRoleAsync(
        Guid employeeId,
        long expectedRowVersion,
        Guid roleId,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        var assignment = await _dbContext.EmployeeRoleAssignments
            .SingleOrDefaultAsync(item => item.EmployeeId == employeeId && item.RoleId == roleId && item.EndedAt == null, cancellationToken)
            ?? throw new EmploymentNotFoundException();
        assignment.End(EndAt(changedAt, assignment.StartedAt));
        employee.Touch(changedAt);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task AssignCommitteeMembershipAsync(
        Guid employeeId,
        long expectedRowVersion,
        OrganizationalGroupMembership membership,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        _dbContext.OrganizationalGroupMemberships.Add(membership);
        employee.Touch(changeSet.PerformedAt);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeCommitteeMembershipAsync(
        Guid employeeId,
        long expectedRowVersion,
        Guid organizationalGroupId,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var employee = await GetTrackedEmployeeAsync(employeeId, cancellationToken);
        SetOriginalRowVersion(employee, expectedRowVersion);
        var membership = await _dbContext.OrganizationalGroupMemberships
            .SingleOrDefaultAsync(item =>
                item.EmployeeId == employeeId
                && item.OrganizationalGroupId == organizationalGroupId
                && item.EndedAt == null,
                cancellationToken)
            ?? throw new EmploymentNotFoundException();
        membership.End(EndAt(changedAt, membership.StartedAt));
        employee.Touch(changedAt);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task HandoverCeoAsync(
        Guid outgoingEmployeeId,
        long outgoingExpectedRowVersion,
        Guid incomingEmployeeId,
        long incomingExpectedRowVersion,
        Guid ceoRoleId,
        DateTimeOffset changedAt,
        EmploymentChangeSet changeSet,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var outgoing = await GetTrackedEmployeeAsync(outgoingEmployeeId, cancellationToken);
        var incoming = await GetTrackedEmployeeAsync(incomingEmployeeId, cancellationToken);
        SetOriginalRowVersion(outgoing, outgoingExpectedRowVersion);
        SetOriginalRowVersion(incoming, incomingExpectedRowVersion);
        var outgoingRole = await _dbContext.EmployeeRoleAssignments
            .Include(assignment => assignment.Role)
            .SingleOrDefaultAsync(assignment =>
                assignment.EmployeeId == outgoingEmployeeId
                && assignment.RoleId == ceoRoleId
                && assignment.EndedAt == null,
                cancellationToken)
            ?? throw new EmploymentNotFoundException();
        outgoingRole.End(EndAt(changedAt, outgoingRole.StartedAt));
        _dbContext.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment(
            Guid.NewGuid(),
            incomingEmployeeId,
            ceoRoleId,
            changedAt,
            outgoingEmployeeId,
            changeSet.Reason));
        outgoing.Touch(changedAt);
        incoming.Touch(changedAt);
        _dbContext.EmploymentChangeSets.Add(changeSet);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    private async Task<Employee> GetTrackedEmployeeAsync(Guid employeeId, CancellationToken cancellationToken) =>
        await _dbContext.Employees.SingleOrDefaultAsync(employee => employee.Id == employeeId, cancellationToken)
        ?? throw new EmploymentNotFoundException();

    private async Task<IReadOnlyList<EmploymentEmployeeSnapshot>> BuildSnapshotsAsync(
        IReadOnlyCollection<Employee> employees,
        CancellationToken cancellationToken)
    {
        var ids = employees.Select(employee => employee.Id).ToArray();
        var jobs = await _dbContext.EmployeeJobAssignments
            .AsNoTracking()
            .Where(assignment => ids.Contains(assignment.EmployeeId))
            .OrderByDescending(assignment => assignment.StartedAt)
            .Select(assignment => new JobRow(
                assignment.EmployeeId,
                assignment.Id,
                assignment.JobTitle,
                assignment.StartedAt,
                assignment.EndedAt,
                assignment.ChangeReason,
                assignment.AssignedByEmployeeId,
                assignment.CreatedAt))
            .ToListAsync(cancellationToken);
        var memberships = await _dbContext.EmployeeDepartmentMemberships
            .AsNoTracking()
            .Where(membership => ids.Contains(membership.EmployeeId))
            .OrderByDescending(membership => membership.StartedAt)
            .Select(membership => new MembershipRow(
                membership.EmployeeId,
                membership.Id,
                membership.DepartmentId,
                membership.StartedAt,
                membership.EndedAt,
                membership.AssignedByEmployeeId,
                membership.ChangeReason,
                membership.CreatedAt))
            .ToListAsync(cancellationToken);
        var departments = await _dbContext.Departments
            .AsNoTracking()
            .ToDictionaryAsync(department => department.Id, cancellationToken);
        var roles = await _dbContext.EmployeeRoleAssignments
            .AsNoTracking()
            .Where(assignment => ids.Contains(assignment.EmployeeId))
            .OrderByDescending(assignment => assignment.StartedAt)
            .Select(assignment => new RoleRow(
                assignment.EmployeeId,
                assignment.Id,
                assignment.RoleId,
                assignment.Role.Code,
                assignment.Role.DisplayName,
                assignment.ScopeDepartmentId,
                assignment.StartedAt,
                assignment.EndedAt,
                assignment.AssignedByEmployeeId,
                assignment.Reason,
                assignment.CreatedAt))
            .ToListAsync(cancellationToken);
        var groups = await _dbContext.OrganizationalGroupMemberships
            .AsNoTracking()
            .Where(membership => ids.Contains(membership.EmployeeId))
            .OrderByDescending(membership => membership.StartedAt)
            .Select(membership => new GroupRow(
                membership.EmployeeId,
                membership.Id,
                membership.OrganizationalGroupId,
                membership.OrganizationalGroup.Code,
                membership.OrganizationalGroup.DisplayName,
                membership.StartedAt,
                membership.EndedAt,
                membership.AssignedByEmployeeId,
                membership.Reason,
                membership.CreatedAt))
            .ToListAsync(cancellationToken);
        var statuses = await _dbContext.EmployeeStatusHistories
            .AsNoTracking()
            .Where(history => ids.Contains(history.EmployeeId))
            .OrderByDescending(history => history.ChangedAt)
            .Select(history => new StatusRow(
                history.EmployeeId,
                history.Id,
                history.PreviousStatus,
                history.NewStatus,
                history.Reason,
                history.ChangedByEmployeeId,
                history.ChangedAt,
                history.OperationId))
            .ToListAsync(cancellationToken);
        var changeSets = await _dbContext.EmploymentChangeSets
            .AsNoTracking()
            .Where(changeSet => ids.Contains(changeSet.TargetEmployeeId))
            .OrderByDescending(changeSet => changeSet.PerformedAt)
            .Select(changeSet => new ChangeSetRow(
                changeSet.TargetEmployeeId,
                changeSet.Id,
                changeSet.OperationType,
                changeSet.PerformedByEmployeeId,
                changeSet.Reason,
                changeSet.BeforeSnapshot,
                changeSet.AfterSnapshot,
                changeSet.CorrelationId,
                changeSet.PerformedAt))
            .ToListAsync(cancellationToken);

        return employees.Select(employee =>
        {
            var employeeJobs = jobs.Where(job => job.EmployeeId == employee.Id)
                .Select(job => new EmployeeJobAssignmentSnapshot(job.Id, job.JobTitle, job.StartedAt, job.EndedAt, job.ChangeReason, job.AssignedByEmployeeId, job.CreatedAt))
                .ToArray();
            var employeeDepartments = memberships.Where(membership => membership.EmployeeId == employee.Id)
                .Select(membership =>
                {
                    departments.TryGetValue(membership.DepartmentId, out var department);
                    return new EmployeeDepartmentMembershipSnapshot(
                        membership.Id,
                        membership.DepartmentId,
                        department?.Code,
                        department?.DisplayName,
                        department?.IsActive,
                        membership.StartedAt,
                        membership.EndedAt,
                        membership.AssignedByEmployeeId,
                        membership.ChangeReason,
                        membership.CreatedAt);
                })
                .ToArray();
            var employeeRoles = roles.Where(role => role.EmployeeId == employee.Id)
                .Select(role => new EmployeeRoleAssignmentSnapshot(role.Id, role.RoleId, role.RoleCode, role.RoleDisplayName, role.ScopeDepartmentId, role.StartedAt, role.EndedAt, role.AssignedByEmployeeId, role.Reason, role.CreatedAt))
                .ToArray();
            var employeeGroups = groups.Where(group => group.EmployeeId == employee.Id)
                .Select(group => new OrganizationalGroupMembershipSnapshot(group.Id, group.OrganizationalGroupId, group.GroupCode, group.GroupDisplayName, group.StartedAt, group.EndedAt, group.AssignedByEmployeeId, group.Reason, group.CreatedAt))
                .ToArray();
            var employeeStatuses = statuses.Where(status => status.EmployeeId == employee.Id)
                .Select(status => new EmployeeStatusHistorySnapshot(status.Id, status.PreviousStatus, status.NewStatus, status.Reason, status.ChangedByEmployeeId, status.ChangedAt, status.OperationId))
                .ToArray();
            var employeeChangeSets = changeSets.Where(changeSet => changeSet.TargetEmployeeId == employee.Id)
                .Select(changeSet => new EmploymentChangeSetSnapshot(changeSet.Id, changeSet.OperationType, changeSet.PerformedByEmployeeId, changeSet.Reason, changeSet.BeforeSnapshot, changeSet.AfterSnapshot, changeSet.CorrelationId, changeSet.PerformedAt))
                .ToArray();
            return new EmploymentEmployeeSnapshot(
                employee.Id,
                employee.EmployeeNumber,
                employee.DisplayName,
                employee.WorkEmail,
                employee.EmploymentStatus,
                employee.HiredAt,
                employee.ActivatedAt,
                employee.DeactivatedAt,
                employee.CreatedByEmployeeId,
                employee.CreatedAt,
                employee.UpdatedAt,
                employee.RowVersion,
                employeeJobs.FirstOrDefault(job => job.EndedAt is null),
                employeeDepartments.FirstOrDefault(department => department.EndedAt is null),
                employeeJobs,
                employeeDepartments,
                employeeRoles,
                employeeGroups,
                employeeStatuses,
                employeeChangeSets);
        }).ToArray();
    }

    private static DateTimeOffset EndAt(DateTimeOffset changedAt, DateTimeOffset startedAt) =>
        changedAt > startedAt ? changedAt : startedAt.AddTicks(1);

    private void SetOriginalRowVersion(Employee employee, long expectedRowVersion) =>
        _dbContext.Entry(employee).Property(item => item.RowVersion).OriginalValue = expectedRowVersion;

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new EmploymentConcurrencyException();
        }
        catch (DbUpdateException)
        {
            throw new EmploymentDependencyUnavailableException("Employment persistence rejected the requested operation.");
        }
    }

    private sealed record JobRow(
        Guid EmployeeId,
        Guid Id,
        string JobTitle,
        DateTimeOffset StartedAt,
        DateTimeOffset? EndedAt,
        string ChangeReason,
        Guid AssignedByEmployeeId,
        DateTimeOffset CreatedAt);

    private sealed record MembershipRow(
        Guid EmployeeId,
        Guid Id,
        Guid DepartmentId,
        DateTimeOffset StartedAt,
        DateTimeOffset? EndedAt,
        Guid? AssignedByEmployeeId,
        string? ChangeReason,
        DateTimeOffset CreatedAt);

    private sealed record RoleRow(
        Guid EmployeeId,
        Guid Id,
        Guid RoleId,
        string? RoleCode,
        string? RoleDisplayName,
        Guid? ScopeDepartmentId,
        DateTimeOffset StartedAt,
        DateTimeOffset? EndedAt,
        Guid? AssignedByEmployeeId,
        string? Reason,
        DateTimeOffset CreatedAt);

    private sealed record GroupRow(
        Guid EmployeeId,
        Guid Id,
        Guid OrganizationalGroupId,
        string? GroupCode,
        string? GroupDisplayName,
        DateTimeOffset StartedAt,
        DateTimeOffset? EndedAt,
        Guid AssignedByEmployeeId,
        string? Reason,
        DateTimeOffset CreatedAt);

    private sealed record StatusRow(
        Guid EmployeeId,
        Guid Id,
        EmploymentStatus? PreviousStatus,
        EmploymentStatus NewStatus,
        string? Reason,
        Guid ChangedByEmployeeId,
        DateTimeOffset ChangedAt,
        Guid OperationId);

    private sealed record ChangeSetRow(
        Guid TargetEmployeeId,
        Guid Id,
        EmploymentChangeOperationType OperationType,
        Guid PerformedByEmployeeId,
        string Reason,
        string? BeforeSnapshot,
        string? AfterSnapshot,
        Guid CorrelationId,
        DateTimeOffset PerformedAt);
}
