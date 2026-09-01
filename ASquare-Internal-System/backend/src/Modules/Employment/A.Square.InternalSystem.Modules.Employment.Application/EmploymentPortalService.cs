using System.Text.Json;
using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Application;

public sealed class EmploymentPortalService : IEmploymentService
{
    private readonly IEmploymentRepository _repository;
    private readonly IEmploymentAuthorization _authorization;
    private readonly EmploymentValidator _validator;
    private readonly TimeProvider _timeProvider;

    public EmploymentPortalService(
        IEmploymentRepository repository,
        IEmploymentAuthorization authorization,
        EmploymentValidator validator,
        TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<IReadOnlyList<EmploymentEmployeeSnapshot>> ListAsync(
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        await RequireCeoAsync(actorEmployeeId, cancellationToken);
        return await _repository.ListAsync(cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> GetAsync(
        Guid actorEmployeeId,
        Guid targetEmployeeId,
        CancellationToken cancellationToken)
    {
        await RequireCeoAsync(actorEmployeeId, cancellationToken);
        return await RequireEmployeeAsync(targetEmployeeId, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> CreateAsync(
        CreateEmployeeCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);

        var employeeDraft = _validator.ValidateEmployee(
            command.EmployeeNumber,
            command.DisplayName,
            command.WorkEmail,
            command.HiredAt,
            command.JobTitle);
        var reason = _validator.ValidateReason(command.Reason, "hiring reason");
        var roleCodes = ValidateInitialRoleCodes(command.InitialRoleCodes);
        var roles = await _repository.GetRolesByCodeAsync(roleCodes, cancellationToken);
        if (roles.Count != roleCodes.Length)
        {
            throw new EmploymentValidationException("One or more initial roles are not configured.");
        }

        ValidateRolePlan(roleCodes, command.DepartmentId);
        if (command.DepartmentId is Guid departmentId
            && !await _repository.IsActiveDepartmentAsync(departmentId, cancellationToken))
        {
            throw new EmploymentValidationException("The selected department is not active.");
        }

        if (roleCodes.Contains(EmploymentRoleCodes.HeadOfDepartment, StringComparer.OrdinalIgnoreCase)
            && command.DepartmentId is Guid headDepartmentId
            && await _repository.HasActiveHeadForDepartmentAsync(headDepartmentId, Guid.Empty, cancellationToken))
        {
            throw new EmploymentValidationException("The selected department already has an active Head.");
        }

        if (roleCodes.Contains(EmploymentRoleCodes.Administration, StringComparer.OrdinalIgnoreCase)
            && await _repository.CountActiveRoleAsync(EmploymentRoleCodes.Administration, cancellationToken) >= 2)
        {
            throw new EmploymentValidationException("The two global administrator positions are already occupied.");
        }

        if (roleCodes.Contains(EmploymentRoleCodes.ChiefExecutiveOfficer, StringComparer.OrdinalIgnoreCase)
            && await _repository.HasActiveCeoAsync(Guid.Empty, cancellationToken))
        {
            throw new EmploymentValidationException("Only one active CEO is permitted.");
        }

        var now = _timeProvider.GetUtcNow();
        var employee = new Employee(
            Guid.NewGuid(),
            employeeDraft.EmployeeNumber,
            employeeDraft.DisplayName,
            employeeDraft.WorkEmail,
            EmploymentStatus.PendingOnboarding,
            employeeDraft.HiredAt,
            command.ActorEmployeeId,
            now);
        var jobAssignment = new EmployeeJobAssignment(
            Guid.NewGuid(),
            employee.Id,
            employeeDraft.JobTitle,
            now,
            reason,
            command.ActorEmployeeId);
        var departmentMembership = command.DepartmentId is Guid selectedDepartmentId
            ? new EmployeeDepartmentMembership(
                Guid.NewGuid(),
                employee.Id,
                selectedDepartmentId,
                now,
                command.ActorEmployeeId,
                reason)
            : null;
        var roleAssignments = roleCodes
            .Select(roleCode => new EmployeeRoleAssignment(
                Guid.NewGuid(),
                employee.Id,
                roles[roleCode].Id,
                now,
                command.ActorEmployeeId,
                reason,
                roleCode == EmploymentRoleCodes.HeadOfDepartment ? command.DepartmentId : null))
            .ToArray();
        var statusHistory = new EmployeeStatusHistory(
            Guid.NewGuid(),
            employee.Id,
            null,
            EmploymentStatus.PendingOnboarding,
            reason,
            command.ActorEmployeeId,
            now,
            command.OperationId);
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.Hire,
            command.ActorEmployeeId,
            reason,
            null,
            new
            {
                employee.EmployeeNumber,
                employee.DisplayName,
                employee.WorkEmail,
                employee.EmploymentStatus,
                employeeDraft.JobTitle,
                command.DepartmentId,
                roleCodes,
            },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeCreated",
            employee.Id,
            null,
            new { employee.EmployeeNumber, employee.DisplayName, employee.WorkEmail, employee.EmploymentStatus },
            command.CorrelationId,
            now);

        await _repository.CreateAsync(
            employee,
            jobAssignment,
            departmentMembership,
            roleAssignments,
            changeSet,
            statusHistory,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> ActivateAsync(
        EmployeeMutationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        if (await _repository.HasStatusOperationAsync(employee.Id, command.OperationId, cancellationToken))
        {
            return employee;
        }

        if (employee.EmploymentStatus != EmploymentStatus.PendingOnboarding)
        {
            throw new EmploymentValidationException("Only pending employees can be activated.");
        }

        if (!await _repository.HasActiveIdentityLinkAsync(employee.Id, cancellationToken))
        {
            throw new EmploymentPrerequisiteException("An active authentication identity link is required before activation.");
        }

        var reason = _validator.ValidateReason(command.Reason, "activation reason");
        var now = _timeProvider.GetUtcNow();
        var history = new EmployeeStatusHistory(
            Guid.NewGuid(),
            employee.Id,
            employee.EmploymentStatus,
            EmploymentStatus.Active,
            reason,
            command.ActorEmployeeId,
            now,
            command.OperationId);
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.Activate,
            command.ActorEmployeeId,
            reason,
            new { employee.EmploymentStatus },
            new { status = EmploymentStatus.Active },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeActivated",
            employee.Id,
            new { employee.EmploymentStatus },
            new { status = EmploymentStatus.Active },
            command.CorrelationId,
            now);
        await _repository.ActivateAsync(employee.Id, command.ExpectedRowVersion, history, changeSet, audit, cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> DeactivateAsync(
        EmployeeMutationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        if (await _repository.HasStatusOperationAsync(employee.Id, command.OperationId, cancellationToken))
        {
            return employee;
        }

        if (employee.EmploymentStatus is not (EmploymentStatus.PendingOnboarding or EmploymentStatus.Active))
        {
            throw new EmploymentValidationException("Only pending or active employees can be deactivated.");
        }

        if (employee.EmploymentStatus == EmploymentStatus.Active
            && employee.RoleHistory.Any(role => role.EndedAt is null && role.RoleCode == EmploymentRoleCodes.ChiefExecutiveOfficer))
        {
            throw new EmploymentValidationException("The active CEO must be handed over before that employee is deactivated.");
        }

        var reason = _validator.ValidateReason(command.Reason, "deactivation reason");
        var now = _timeProvider.GetUtcNow();
        var history = new EmployeeStatusHistory(
            Guid.NewGuid(),
            employee.Id,
            employee.EmploymentStatus,
            EmploymentStatus.Deactivated,
            reason,
            command.ActorEmployeeId,
            now,
            command.OperationId);
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.Deactivate,
            command.ActorEmployeeId,
            reason,
            new { employee.EmploymentStatus, employee.CurrentDepartment, employee.RoleHistory },
            new { status = EmploymentStatus.Deactivated, activeAssignmentsEnded = true },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeDeactivated",
            employee.Id,
            new { employee.EmploymentStatus },
            new { status = EmploymentStatus.Deactivated },
            command.CorrelationId,
            now);
        await _repository.DeactivateAsync(
            employee.Id,
            command.ExpectedRowVersion,
            now,
            history,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> ReactivateAsync(
        EmployeeMutationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        if (await _repository.HasStatusOperationAsync(employee.Id, command.OperationId, cancellationToken))
        {
            return employee;
        }

        if (employee.EmploymentStatus != EmploymentStatus.Deactivated)
        {
            throw new EmploymentValidationException("Only deactivated employees can be reactivated.");
        }

        if (!await _repository.HasActiveIdentityLinkAsync(employee.Id, cancellationToken))
        {
            throw new EmploymentPrerequisiteException("An active authentication identity link is required before reactivation.");
        }

        var reason = _validator.ValidateReason(command.Reason, "reactivation reason");
        var now = _timeProvider.GetUtcNow();
        var history = new EmployeeStatusHistory(
            Guid.NewGuid(),
            employee.Id,
            employee.EmploymentStatus,
            EmploymentStatus.Active,
            reason,
            command.ActorEmployeeId,
            now,
            command.OperationId);
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.Reactivate,
            command.ActorEmployeeId,
            reason,
            new { employee.EmploymentStatus },
            new { status = EmploymentStatus.Active },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeReactivated",
            employee.Id,
            new { employee.EmploymentStatus },
            new { status = EmploymentStatus.Active },
            command.CorrelationId,
            now);
        await _repository.ActivateAsync(employee.Id, command.ExpectedRowVersion, history, changeSet, audit, cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> PromoteAsync(
        PromoteEmployeeCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        EnsureActive(employee);
        var jobTitle = _validator.ValidateJobTitle(command.JobTitle);
        var reason = _validator.ValidateReason(command.Reason, "promotion reason");
        if (employee.CurrentJob is not null
            && string.Equals(employee.CurrentJob.JobTitle, jobTitle, StringComparison.OrdinalIgnoreCase))
        {
            throw new EmploymentValidationException("The new job title must differ from the current title.");
        }

        var now = _timeProvider.GetUtcNow();
        var newJob = new EmployeeJobAssignment(
            Guid.NewGuid(),
            employee.Id,
            jobTitle,
            now,
            reason,
            command.ActorEmployeeId);
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.Promote,
            command.ActorEmployeeId,
            reason,
            new { employee.CurrentJob },
            new { jobTitle },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeePromoted",
            employee.Id,
            new { employee.CurrentJob },
            new { jobTitle },
            command.CorrelationId,
            now);
        await _repository.PromoteAsync(
            employee.Id,
            command.ExpectedRowVersion,
            newJob,
            now,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> TransferAsync(
        TransferEmployeeCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        EnsureActive(employee);
        if (command.DepartmentId == Guid.Empty
            || !await _repository.IsActiveDepartmentAsync(command.DepartmentId, cancellationToken))
        {
            throw new EmploymentValidationException("The destination department must be active.");
        }

        if (employee.RoleHistory.Any(role => role.EndedAt is null
                && role.RoleCode is EmploymentRoleCodes.Administration or EmploymentRoleCodes.ChiefExecutiveOfficer))
        {
            throw new EmploymentValidationException("Global administrators and the CEO cannot hold a department membership.");
        }

        if (employee.CurrentDepartment?.DepartmentId == command.DepartmentId)
        {
            throw new EmploymentValidationException("The employee is already in the selected department.");
        }

        var reason = _validator.ValidateReason(command.Reason, "transfer reason");
        var now = _timeProvider.GetUtcNow();
        var membership = new EmployeeDepartmentMembership(
            Guid.NewGuid(),
            employee.Id,
            command.DepartmentId,
            now,
            command.ActorEmployeeId,
            reason);
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.Transfer,
            command.ActorEmployeeId,
            reason,
            new { employee.CurrentDepartment, employee.RoleHistory },
            new { departmentId = command.DepartmentId },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeTransferred",
            employee.Id,
            new { department = employee.CurrentDepartment?.DepartmentId },
            new { department = command.DepartmentId },
            command.CorrelationId,
            now);
        await _repository.TransferAsync(
            employee.Id,
            command.ExpectedRowVersion,
            membership,
            now,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> RevokeDepartmentAsync(
        EmployeeMutationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        EnsureActive(employee);
        if (employee.CurrentDepartment is null)
        {
            throw new EmploymentValidationException("The employee has no active department membership.");
        }

        if (employee.RoleHistory.Any(role => role.EndedAt is null
                && role.RoleCode is EmploymentRoleCodes.Administration or EmploymentRoleCodes.ChiefExecutiveOfficer))
        {
            throw new EmploymentValidationException("Global administrators and the CEO cannot hold a department membership.");
        }

        var reason = _validator.ValidateReason(command.Reason, "department-revocation reason");
        var now = _timeProvider.GetUtcNow();
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.RevokeDepartment,
            command.ActorEmployeeId,
            reason,
            new { department = employee.CurrentDepartment.DepartmentId },
            new { department = (Guid?)null },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeDepartmentRevoked",
            employee.Id,
            new { department = employee.CurrentDepartment.DepartmentId },
            new { department = (Guid?)null },
            command.CorrelationId,
            now);
        await _repository.RevokeDepartmentAsync(
            employee.Id,
            command.ExpectedRowVersion,
            now,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> AssignRoleAsync(
        AssignRoleCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        EnsureActive(employee);
        var roleCode = CanonicalizeRoleCode(_validator.ValidateRoleCode(command.RoleCode));
        var reason = _validator.ValidateReason(command.Reason, "role-assignment reason");
        var roles = await _repository.GetRolesByCodeAsync([roleCode], cancellationToken);
        if (!roles.TryGetValue(roleCode, out var role))
        {
            throw new EmploymentValidationException("The requested role is not configured.");
        }

        if (employee.RoleHistory.Any(item => item.EndedAt is null && item.RoleCode == roleCode))
        {
            throw new EmploymentValidationException("The employee already has this active role.");
        }

        var scopeDepartmentId = roleCode == EmploymentRoleCodes.HeadOfDepartment
            ? employee.CurrentDepartment?.DepartmentId
            : null;
        if (roleCode == EmploymentRoleCodes.HeadOfDepartment)
        {
            if (scopeDepartmentId is null)
            {
                throw new EmploymentValidationException("A Head must have an active department membership.");
            }

            if (await _repository.HasActiveHeadForDepartmentAsync(scopeDepartmentId.Value, employee.Id, cancellationToken))
            {
                throw new EmploymentValidationException("The selected department already has an active Head.");
            }
        }
        else if (roleCode == EmploymentRoleCodes.Administration)
        {
            if (employee.CurrentDepartment is not null)
            {
                throw new EmploymentValidationException("An Administration role must not have a department membership.");
            }

            if (await _repository.CountActiveRoleAsync(roleCode, cancellationToken) >= 2)
            {
                throw new EmploymentValidationException("The two global administrator positions are already occupied.");
            }
        }
        else if (roleCode == EmploymentRoleCodes.ChiefExecutiveOfficer)
        {
            if (employee.CurrentDepartment is not null
                || await _repository.HasActiveCeoAsync(employee.Id, cancellationToken))
            {
                throw new EmploymentValidationException("The CEO role is global and only one active CEO is permitted.");
            }

            if (!await _repository.HasActiveIdentityLinkAsync(employee.Id, cancellationToken))
            {
                throw new EmploymentPrerequisiteException("An active authentication identity link is required before assigning the CEO role.");
            }
        }

        var now = _timeProvider.GetUtcNow();
        var assignment = new EmployeeRoleAssignment(
            Guid.NewGuid(),
            employee.Id,
            role.Id,
            now,
            command.ActorEmployeeId,
            reason,
            scopeDepartmentId);
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.AssignRole,
            command.ActorEmployeeId,
            reason,
            new { roleCode },
            new { roleCode, scopeDepartmentId },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeRoleAssigned",
            employee.Id,
            null,
            new { roleCode, scopeDepartmentId },
            command.CorrelationId,
            now);
        await _repository.AssignRoleAsync(
            employee.Id,
            command.ExpectedRowVersion,
            assignment,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> RevokeRoleAsync(
        RevokeRoleCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        EnsureActive(employee);
        var roleCode = CanonicalizeRoleCode(_validator.ValidateRoleCode(command.RoleCode));
        var reason = _validator.ValidateReason(command.Reason, "role-revocation reason");
        var role = employee.RoleHistory.FirstOrDefault(item => item.EndedAt is null && item.RoleCode == roleCode);
        if (role is null)
        {
            throw new EmploymentValidationException("The employee does not have this active role.");
        }

        if (roleCode == EmploymentRoleCodes.ChiefExecutiveOfficer)
        {
            throw new EmploymentValidationException("The active CEO role must be transferred through CEO handover.");
        }

        var now = _timeProvider.GetUtcNow();
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.RevokeRole,
            command.ActorEmployeeId,
            reason,
            new { roleCode },
            new { roleCode, revoked = true },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeRoleRevoked",
            employee.Id,
            new { roleCode },
            new { roleCode, revoked = true },
            command.CorrelationId,
            now);
        await _repository.RevokeRoleAsync(
            employee.Id,
            command.ExpectedRowVersion,
            role.RoleId,
            now,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> AssignCommitteeMembershipAsync(
        AssignCommitteeMembershipCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        EnsureActive(employee);
        if (command.OrganizationalGroupId == Guid.Empty
            || !await _repository.IsActiveOrganizationalGroupAsync(command.OrganizationalGroupId, cancellationToken))
        {
            throw new EmploymentValidationException("The organizational group is not active.");
        }

        if (await _repository.HasActiveCommitteeMembershipAsync(employee.Id, command.OrganizationalGroupId, cancellationToken))
        {
            throw new EmploymentValidationException("The employee is already an active member of this organizational group.");
        }

        var reason = _validator.ValidateReason(command.Reason, "committee-membership reason");
        var now = _timeProvider.GetUtcNow();
        var membership = new OrganizationalGroupMembership(
            Guid.NewGuid(),
            command.OrganizationalGroupId,
            employee.Id,
            now,
            command.ActorEmployeeId,
            reason);
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.CommitteeChange,
            command.ActorEmployeeId,
            reason,
            new { organizationalGroupId = command.OrganizationalGroupId, active = false },
            new { organizationalGroupId = command.OrganizationalGroupId, active = true },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeCommitteeMembershipAssigned",
            employee.Id,
            null,
            new { organizationalGroupId = command.OrganizationalGroupId },
            command.CorrelationId,
            now);
        await _repository.AssignCommitteeMembershipAsync(
            employee.Id,
            command.ExpectedRowVersion,
            membership,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> RevokeCommitteeMembershipAsync(
        RevokeCommitteeMembershipCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var employee = await RequireEmployeeAsync(command.TargetEmployeeId, cancellationToken);
        EnsureActive(employee);
        if (!employee.CommitteeHistory.Any(item => item.EndedAt is null
                && item.OrganizationalGroupId == command.OrganizationalGroupId))
        {
            throw new EmploymentValidationException("The employee is not an active member of this organizational group.");
        }

        var reason = _validator.ValidateReason(command.Reason, "committee-membership revocation reason");
        var now = _timeProvider.GetUtcNow();
        var changeSet = CreateChangeSet(
            employee.Id,
            EmploymentChangeOperationType.CommitteeChange,
            command.ActorEmployeeId,
            reason,
            new { organizationalGroupId = command.OrganizationalGroupId, active = true },
            new { organizationalGroupId = command.OrganizationalGroupId, active = false },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "EmployeeCommitteeMembershipRevoked",
            employee.Id,
            new { organizationalGroupId = command.OrganizationalGroupId },
            new { organizationalGroupId = command.OrganizationalGroupId, revoked = true },
            command.CorrelationId,
            now);
        await _repository.RevokeCommitteeMembershipAsync(
            employee.Id,
            command.ExpectedRowVersion,
            command.OrganizationalGroupId,
            now,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(employee.Id, cancellationToken);
    }

    public async Task<EmploymentEmployeeSnapshot> HandoverCeoAsync(
        HandoverCeoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireCeoAsync(command.ActorEmployeeId, cancellationToken);
        EnsureOperationId(command.OperationId);
        var outgoing = await RequireEmployeeAsync(command.ActorEmployeeId, cancellationToken);
        var incoming = await RequireEmployeeAsync(command.IncomingEmployeeId, cancellationToken);
        EnsureActive(incoming);
        if (incoming.Id == outgoing.Id)
        {
            throw new EmploymentValidationException("The incoming CEO must be a different employee.");
        }

        if (incoming.CurrentDepartment is not null
            || incoming.RoleHistory.Any(role => role.EndedAt is null && role.RoleCode == EmploymentRoleCodes.ChiefExecutiveOfficer))
        {
            throw new EmploymentValidationException("The incoming CEO must be global and cannot already hold an active CEO role.");
        }

        if (!await _repository.HasActiveIdentityLinkAsync(incoming.Id, cancellationToken))
        {
            throw new EmploymentPrerequisiteException("An active authentication identity link is required before CEO handover.");
        }

        var roles = await _repository.GetRolesByCodeAsync([EmploymentRoleCodes.ChiefExecutiveOfficer], cancellationToken);
        if (!roles.TryGetValue(EmploymentRoleCodes.ChiefExecutiveOfficer, out var ceoRole))
        {
            throw new EmploymentValidationException("The CEO role is not configured.");
        }

        var reason = _validator.ValidateReason(command.Reason, "CEO handover reason");
        var now = _timeProvider.GetUtcNow();
        var changeSet = CreateChangeSet(
            incoming.Id,
            EmploymentChangeOperationType.CeoHandover,
            command.ActorEmployeeId,
            reason,
            new { outgoingEmployeeId = outgoing.Id, outgoingRole = EmploymentRoleCodes.ChiefExecutiveOfficer },
            new { incomingEmployeeId = incoming.Id, incomingRole = EmploymentRoleCodes.ChiefExecutiveOfficer },
            command.CorrelationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "CeoHandover",
            incoming.Id,
            new { outgoingEmployeeId = outgoing.Id },
            new { incomingEmployeeId = incoming.Id },
            command.CorrelationId,
            now);
        await _repository.HandoverCeoAsync(
            outgoing.Id,
            command.OutgoingExpectedRowVersion,
            incoming.Id,
            command.IncomingExpectedRowVersion,
            ceoRole.Id,
            now,
            changeSet,
            audit,
            cancellationToken);
        return await RequireEmployeeAsync(incoming.Id, cancellationToken);
    }

    private async Task<EmploymentAuthorizationSnapshot> RequireCeoAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var actor = await _authorization.GetAsync(employeeId, cancellationToken);
        if (actor is not { IsActive: true, IsCeo: true })
        {
            throw new EmploymentAccessDeniedException();
        }

        return actor;
    }

    private async Task<EmploymentEmployeeSnapshot> RequireEmployeeAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        await _repository.GetAsync(employeeId, cancellationToken)
        ?? throw new EmploymentNotFoundException();

    private static void EnsureActive(EmploymentEmployeeSnapshot employee)
    {
        if (employee.EmploymentStatus != EmploymentStatus.Active)
        {
            throw new EmploymentValidationException("The employee must be active for this operation.");
        }
    }

    private string[] ValidateInitialRoleCodes(IReadOnlyCollection<string> roleCodes)
    {
        if (roleCodes is null)
        {
            throw new EmploymentValidationException("At least the Employee role is required.");
        }

        var normalized = roleCodes
            .Select(code => CanonicalizeRoleCode(_validator.ValidateRoleCode(code)))
            .Where(code => code.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (normalized.Length == 0
            || !normalized.Contains(EmploymentRoleCodes.Employee, StringComparer.OrdinalIgnoreCase))
        {
            throw new EmploymentValidationException("At least the Employee role is required.");
        }

        return normalized;
    }

    private static string CanonicalizeRoleCode(string roleCode) =>
        roleCode switch
        {
            var code when string.Equals(code, EmploymentRoleCodes.Employee, StringComparison.OrdinalIgnoreCase) => EmploymentRoleCodes.Employee,
            var code when string.Equals(code, EmploymentRoleCodes.HeadOfDepartment, StringComparison.OrdinalIgnoreCase) => EmploymentRoleCodes.HeadOfDepartment,
            var code when string.Equals(code, EmploymentRoleCodes.Administration, StringComparison.OrdinalIgnoreCase) => EmploymentRoleCodes.Administration,
            var code when string.Equals(code, EmploymentRoleCodes.ChiefExecutiveOfficer, StringComparison.OrdinalIgnoreCase) => EmploymentRoleCodes.ChiefExecutiveOfficer,
            _ => roleCode,
        };

    private static void ValidateRolePlan(IReadOnlyCollection<string> roleCodes, Guid? departmentId)
    {
        var hasDepartment = departmentId is not null;
        var hasHead = roleCodes.Contains(EmploymentRoleCodes.HeadOfDepartment, StringComparer.OrdinalIgnoreCase);
        var hasGlobalRole = roleCodes.Contains(EmploymentRoleCodes.Administration, StringComparer.OrdinalIgnoreCase)
            || roleCodes.Contains(EmploymentRoleCodes.ChiefExecutiveOfficer, StringComparer.OrdinalIgnoreCase);
        if (hasHead && !hasDepartment)
        {
            throw new EmploymentValidationException("A Head requires a department.");
        }

        if (hasGlobalRole && hasDepartment)
        {
            throw new EmploymentValidationException("Global roles cannot have a department.");
        }

        if (!hasGlobalRole && !hasDepartment)
        {
            throw new EmploymentValidationException("Ordinary employees must have a department.");
        }
    }

    private static void EnsureOperationId(Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new EmploymentValidationException("A non-empty employment operation id is required.");
        }
    }

    private static EmploymentChangeSet CreateChangeSet(
        Guid targetEmployeeId,
        EmploymentChangeOperationType operationType,
        Guid actorEmployeeId,
        string reason,
        object? before,
        object? after,
        Guid correlationId,
        DateTimeOffset performedAt) =>
        new(
            Guid.NewGuid(),
            targetEmployeeId,
            operationType,
            actorEmployeeId,
            reason,
            Serialize(before),
            Serialize(after),
            correlationId,
            performedAt);

    private static AuditEvent CreateAudit(
        Guid actorEmployeeId,
        string operation,
        Guid targetId,
        object? before,
        object? after,
        Guid correlationId,
        DateTimeOffset occurredAt) =>
        new(
            Guid.NewGuid(),
            actorEmployeeId,
            operation,
            "employee",
            targetId,
            Serialize(before),
            Serialize(after),
            correlationId,
            occurredAt);

    private static string? Serialize(object? value) =>
        value is null ? null : JsonSerializer.Serialize(value);
}
