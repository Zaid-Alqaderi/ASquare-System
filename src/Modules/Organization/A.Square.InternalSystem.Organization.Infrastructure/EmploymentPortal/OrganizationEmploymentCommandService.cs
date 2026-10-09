using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Organization.Infrastructure.EmploymentPortal;

/// <summary>
/// D-034: the single writer of Organization's employment tables (<c>employees</c>, <c>employee_role_assignments</c>,
/// <c>employee_department_memberships</c>, <c>employee_status_history</c>, <c>employment_change_sets</c>,
/// <c>employee_job_assignments</c>). Employment Portal (<c>EmploymentPortal.Api</c> and <c>.Application</c>) writes no
/// tables itself: it defines the use-case port, <see cref="IEmploymentPortalCommandService"/>, and this Organization-owned
/// service implements it. Moved here unsplit from central Persistence; splitting it into per-operation Organization
/// application services is a later step.
/// </summary>
public sealed class OrganizationEmploymentCommandService(
    IInternalSystemDbSession database,
    ISharedAuditEventWriter auditWriter,
    IEmployeeCredentialQueryService identityCredentials,
    IOrganizationalGroupMembershipCommandService committeeMemberships,
    IEmployeeProfileProvisioningService profileProvisioning,
    TimeProvider timeProvider) : IEmploymentPortalCommandService
{
    private const string ChangeSetCorrelationUniqueConstraint = "ux_employment_change_sets_correlation_id";
    private const string StatusHistoryOperationUniqueConstraint = "ux_employee_status_history_operation_id";

    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public Task<EmploymentPortalMutationResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        EmploymentPortalCreateDocument document,
        Guid correlationId,
        Guid operationId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(
            caller,
            resourceEmployeeId: null,
            async () =>
            {
                ArgumentNullException.ThrowIfNull(document);
                string error;
                if (!EmploymentPortalFieldNormalization.TryNormalizeRequired(
                        document.DisplayName,
                        EmploymentPortalFieldNormalization.DisplayNameMaxScalars,
                        "display name",
                        out var displayName,
                        out error)
                    || !EmploymentPortalFieldNormalization.TryNormalizeWorkEmail(document.WorkEmail, out var workEmail, out error)
                    || !EmploymentPortalFieldNormalization.TryNormalizeGender(document.Gender, out var genderCode, out error)
                    || !EmploymentPortalAggregateValidation.TryNormalizeJobTitle(document.JobTitle, out var jobTitle, out error)
                    || !EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out error)
                    || !EmploymentPortalAggregateValidation.TryValidateRolePlan(
                        document.InitialRoleAssignments,
                        document.DepartmentId,
                        allowCeoRole: false,
                        out var roles,
                        out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                if (roles.Any(role => role.RoleCode == RoleCodes.CEO))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(
                        "The CEO role may only be assigned through CEO handover.");
                }

                var hireFingerprint = EmploymentPortalCorrelationFingerprint.BuildHire(
                    EmploymentPortalFieldNormalization.NormalizeWorkEmailKey(workEmail),
                    jobTitle);
                var correlationReplay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.Hire,
                    expectedTargetEmployeeId: null,
                    caller.EmployeeId,
                    reason,
                    hireFingerprint,
                    cancellationToken);
                if (correlationReplay is not null)
                {
                    return correlationReplay;
                }

                var operationReplay = await TryStatusOperationReplayAsync(
                    operationId,
                    expectedEmployeeId: null,
                    EmploymentStatus.PendingOnboarding,
                    EmploymentStatus.PendingOnboarding,
                    cancellationToken);
                if (operationReplay is not null)
                {
                    return operationReplay;
                }

                var emailKey = EmploymentPortalFieldNormalization.NormalizeWorkEmailKey(workEmail);
                if (await database.Set<Employee>().AsNoTracking()
                        .AnyAsync(employee => employee.NormalizedWorkEmail == emailKey, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Conflict("Work email is already in use.");
                }

                if (document.DepartmentId is Guid departmentId)
                {
                    var departmentOk = await database.Set<Department>().AsNoTracking()
                        .AnyAsync(department => department.Id == departmentId && department.IsActive, cancellationToken);
                    if (!departmentOk)
                    {
                        return new EmploymentPortalMutationResult.ValidationFailed("The department is invalid.");
                    }
                }

                var roleCatalog = await LoadRoleCatalogAsync(cancellationToken);
                if (!TryResolveRoleIds(roles, roleCatalog, out var rolePairs, out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var headRole = roles.FirstOrDefault(role => role.RoleCode == RoleCodes.HeadOfDepartment);
                if (headRole is not null
                    && headRole.ScopeDepartmentId is Guid headScope
                    && await HasActiveHeadForDepartmentAsync(headScope, excludingEmployeeId: null, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "The destination department already has an active HeadOfDepartment.");
                }

                var employeeNumber = await GenerateEmployeeNumberAsync(cancellationToken);
                var username = await GenerateEmployeeUsernameAsync(displayName, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var employeeId = Guid.NewGuid();
                await using var hireTransaction = headRole is not null
                    ? await database.Database.BeginTransactionAsync(cancellationToken)
                    : null;
                try
                {
                    var employee = new Employee
                    {
                        Id = employeeId,
                        EmployeeNumber = employeeNumber,
                        DisplayName = displayName,
                        Username = username,
                        WorkEmail = workEmail,
                        NormalizedWorkEmail = emailKey,
                        Gender = Enum.Parse<Gender>(genderCode),
                        EmploymentStatus = EmploymentStatus.PendingOnboarding,
                        HiredAt = document.HiredAt,
                        ActivatedAt = null,
                        DeactivatedAt = null,
                        CreatedByEmployeeId = caller.EmployeeId,
                        CreatedAt = now,
                        UpdatedAt = now,
                        RowVersion = Guid.NewGuid(),
                    };
                    database.Set<Employee>().Add(employee);

                    database.Set<EmployeeJobAssignment>().Add(new EmployeeJobAssignment
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = employeeId,
                        JobTitle = jobTitle,
                        StartedAt = now,
                        EndedAt = null,
                        ChangeReason = reason,
                        AssignedByEmployeeId = caller.EmployeeId,
                        CreatedAt = now,
                    });

                    if (document.DepartmentId is Guid hireDepartmentId)
                    {
                        database.Set<EmployeeDepartmentMembership>().Add(new EmployeeDepartmentMembership
                        {
                            Id = Guid.NewGuid(),
                            EmployeeId = employeeId,
                            DepartmentId = hireDepartmentId,
                            StartedAt = now,
                            EndedAt = null,
                            AssignedByEmployeeId = caller.EmployeeId,
                            ChangeReason = reason,
                            CreatedAt = now,
                        });
                    }

                    // enforce_head_department_membership: persist department before Head role insert.
                    if (headRole is not null)
                    {
                        await database.SaveChangesAsync(cancellationToken);
                    }

                    foreach (var (roleId, scope) in rolePairs)
                    {
                        database.Set<EmployeeRoleAssignment>().Add(new EmployeeRoleAssignment
                        {
                            Id = Guid.NewGuid(),
                            EmployeeId = employeeId,
                            RoleId = roleId,
                            ScopeDepartmentId = scope,
                            StartedAt = now,
                            EndedAt = null,
                            AssignedByEmployeeId = caller.EmployeeId,
                            Reason = reason,
                            CreatedAt = now,
                        });
                    }

                    database.Set<EmployeeStatusHistory>().Add(new EmployeeStatusHistory(
                        Guid.NewGuid(),
                        employeeId,
                        EmploymentStatus.PendingOnboarding,
                        EmploymentStatus.PendingOnboarding,
                        reason,
                        caller.EmployeeId,
                        now,
                        operationId));

                    var after = EmploymentPortalMapping.BuildSnapshotFromState(
                        employee,
                        jobTitle,
                        document.DepartmentId,
                        roles.Select(role => role.RoleCode).ToArray(),
                        Array.Empty<Guid>());
                    database.Set<EmploymentChangeSet>().Add(new EmploymentChangeSet(
                        Guid.NewGuid(),
                        employeeId,
                        EmploymentPortalOperationTypes.Hire,
                        caller.EmployeeId,
                        reason,
                        new EmploymentAuditSnapshot(),
                        after,
                        correlationId,
                        now));

                    await profileProvisioning.ProvisionEmptyProfileAsync(employeeId, cancellationToken);
                    var created = await SaveCreatedAsync(
                        employeeId,
                        correlationId,
                        EmploymentPortalOperationTypes.Hire,
                        caller.EmployeeId,
                        reason,
                        hireFingerprint,
                        operationId,
                        cancellationToken);
                    if (hireTransaction is not null)
                    {
                        if (created is EmploymentPortalMutationResult.Created)
                        {
                            await hireTransaction.CommitAsync(cancellationToken);
                        }
                        else
                        {
                            await hireTransaction.RollbackAsync(cancellationToken);
                            database.ChangeTracker.Clear();
                        }
                    }

                    return created;
                }
                catch
                {
                    if (hireTransaction is not null)
                    {
                        await hireTransaction.RollbackAsync(cancellationToken);
                        database.ChangeTracker.Clear();
                    }

                    throw;
                }
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> PatchAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalPatchDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                string? displayName = null;
                string? workEmail = null;
                if (document.DisplayName is not null
                    && !EmploymentPortalFieldNormalization.TryNormalizeRequired(
                        document.DisplayName,
                        EmploymentPortalFieldNormalization.DisplayNameMaxScalars,
                        "display name",
                        out displayName,
                        out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                if (document.WorkEmail is not null
                    && !EmploymentPortalFieldNormalization.TryNormalizeWorkEmail(document.WorkEmail, out workEmail, out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                if (displayName is null && workEmail is null)
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(
                        "At least one of displayName or workEmail must be supplied.");
                }

                var patchFingerprint = EmploymentPortalCorrelationFingerprint.BuildPatch(displayName, workEmail);
                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.UpdateEmployee,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    patchFingerprint,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                if (workEmail is not null)
                {
                    var emailKey = EmploymentPortalFieldNormalization.NormalizeWorkEmailKey(workEmail);
                    var emailTaken = await database.Set<Employee>().AsNoTracking()
                        .AnyAsync(
                            candidate => candidate.Id != employeeId && candidate.NormalizedWorkEmail == emailKey,
                            cancellationToken);
                    if (emailTaken)
                    {
                        return new EmploymentPortalMutationResult.Conflict("Work email is already in use.");
                    }
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                if (displayName is not null)
                {
                    employee.DisplayName = displayName;
                }

                if (workEmail is not null)
                {
                    employee.WorkEmail = workEmail;
                    employee.NormalizedWorkEmail = EmploymentPortalFieldNormalization.NormalizeWorkEmailKey(workEmail);
                }

                employee.UpdatedAt = now;
                return await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.UpdateEmployee,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken,
                    fingerprint: patchFingerprint);
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> ActivateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        Guid operationId,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleStatusAsync(
            caller,
            employeeId,
            document,
            correlationId,
            operationId,
            EmploymentPortalOperationTypes.Activate,
            EmploymentStatus.PendingOnboarding,
            EmploymentStatus.Active,
            requireIdentityCredential: true,
            beforeTransition: null,
            afterTransition: (employee, now) =>
            {
                employee.ActivatedAt = now;
                employee.DeactivatedAt = null;
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> DeactivateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        Guid operationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var correlationReplay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.Deactivate,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    fingerprint: null,
                    cancellationToken);
                if (correlationReplay is not null)
                {
                    return correlationReplay;
                }

                var operationReplay = await TryStatusOperationReplayAsync(
                    operationId,
                    employeeId,
                    expectedPrevious: null,
                    EmploymentStatus.Deactivated,
                    cancellationToken);
                if (operationReplay is not null)
                {
                    return operationReplay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                if (employee.EmploymentStatus is not (EmploymentStatus.PendingOnboarding or EmploymentStatus.Active))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "Only PendingOnboarding or Active employees may be deactivated.");
                }

                if (await IsActiveCeoEmployeeAsync(employeeId, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "The active CEO cannot be deactivated; perform CEO handover first.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var effectiveAt = await ResolveMutationEffectiveAtAsync(
                    now,
                    employeeId,
                    EffectiveFacetKinds.Jobs
                    | EffectiveFacetKinds.Departments
                    | EffectiveFacetKinds.Roles
                    | EffectiveFacetKinds.Committee,
                    cancellationToken);
                var previous = employee.EmploymentStatus;
                employee.EmploymentStatus = EmploymentStatus.Deactivated;
                employee.DeactivatedAt = now;
                employee.UpdatedAt = now;

                await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    await EndActiveFacetsAsync(
                        employeeId,
                        caller.EmployeeId,
                        reason,
                        effectiveAt,
                        endCommittee: true,
                        cancellationToken);

                    database.Set<EmployeeStatusHistory>().Add(new EmployeeStatusHistory(
                        Guid.NewGuid(),
                        employeeId,
                        previous,
                        EmploymentStatus.Deactivated,
                        reason,
                        caller.EmployeeId,
                        now,
                        operationId));

                    var result = await CommitMutationAsync(
                        employeeId,
                        EmploymentPortalOperationTypes.Deactivate,
                        caller.EmployeeId,
                        reason,
                        before,
                        correlationId,
                        now,
                        cancellationToken,
                        operationId);
                    if (result is EmploymentPortalMutationResult.Success)
                    {
                        await transaction.CommitAsync(cancellationToken);
                    }
                    else
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        database.ChangeTracker.Clear();
                    }

                    return result;
                }
                catch
                {
                    await transaction.RollbackAsync(cancellationToken);
                    database.ChangeTracker.Clear();
                    throw;
                }
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> ReactivateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalReactivateDocument document,
        Guid correlationId,
        Guid operationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error)
                    || !EmploymentPortalAggregateValidation.TryNormalizeJobTitle(document.JobTitle, out var jobTitle, out error)
                    || !EmploymentPortalAggregateValidation.TryValidateRolePlan(
                        document.RoleAssignments,
                        document.DepartmentId,
                        allowCeoRole: false,
                        out var roles,
                        out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var reactivateFingerprint = EmploymentPortalCorrelationFingerprint.BuildReactivate(
                    jobTitle,
                    document.DepartmentId,
                    roles.Select(role => role.RoleCode));
                var correlationReplay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.Reactivate,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    reactivateFingerprint,
                    cancellationToken);
                if (correlationReplay is not null)
                {
                    return correlationReplay;
                }

                var operationReplay = await TryStatusOperationReplayAsync(
                    operationId,
                    employeeId,
                    EmploymentStatus.Deactivated,
                    EmploymentStatus.Active,
                    cancellationToken);
                if (operationReplay is not null)
                {
                    return operationReplay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                if (employee.EmploymentStatus != EmploymentStatus.Deactivated)
                {
                    return new EmploymentPortalMutationResult.Invalid("Only Deactivated employees may be reactivated.");
                }

                if (!await identityCredentials.HasActiveCredentialAsync(employeeId, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "Reactivation requires an active Identity credential.");
                }

                if (document.DepartmentId is Guid departmentId)
                {
                    var departmentOk = await database.Set<Department>().AsNoTracking()
                        .AnyAsync(department => department.Id == departmentId && department.IsActive, cancellationToken);
                    if (!departmentOk)
                    {
                        return new EmploymentPortalMutationResult.ValidationFailed("The department is invalid.");
                    }
                }

                var roleCatalog = await LoadRoleCatalogAsync(cancellationToken);
                if (!TryResolveRoleIds(roles, roleCatalog, out var rolePairs, out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var headRole = roles.FirstOrDefault(role => role.RoleCode == RoleCodes.HeadOfDepartment);
                if (headRole is not null
                    && headRole.ScopeDepartmentId is Guid headScope
                    && await HasActiveHeadForDepartmentAsync(headScope, excludingEmployeeId: null, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "The destination department already has an active HeadOfDepartment.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                await using var reactivateTransaction = headRole is not null
                    ? await database.Database.BeginTransactionAsync(cancellationToken)
                    : null;
                try
                {
                    employee.EmploymentStatus = EmploymentStatus.Active;
                    employee.ActivatedAt = now;
                    employee.DeactivatedAt = null;
                    employee.UpdatedAt = now;

                    database.Set<EmployeeJobAssignment>().Add(new EmployeeJobAssignment
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = employeeId,
                        JobTitle = jobTitle,
                        StartedAt = now,
                        EndedAt = null,
                        ChangeReason = reason,
                        AssignedByEmployeeId = caller.EmployeeId,
                        CreatedAt = now,
                    });

                    if (document.DepartmentId is Guid reactivateDepartmentId)
                    {
                        database.Set<EmployeeDepartmentMembership>().Add(new EmployeeDepartmentMembership
                        {
                            Id = Guid.NewGuid(),
                            EmployeeId = employeeId,
                            DepartmentId = reactivateDepartmentId,
                            StartedAt = now,
                            EndedAt = null,
                            AssignedByEmployeeId = caller.EmployeeId,
                            ChangeReason = reason,
                            CreatedAt = now,
                        });
                    }

                    // enforce_head_department_membership: persist department before Head role insert.
                    if (headRole is not null)
                    {
                        await database.SaveChangesAsync(cancellationToken);
                    }

                    foreach (var (roleId, scope) in rolePairs)
                    {
                        database.Set<EmployeeRoleAssignment>().Add(new EmployeeRoleAssignment
                        {
                            Id = Guid.NewGuid(),
                            EmployeeId = employeeId,
                            RoleId = roleId,
                            ScopeDepartmentId = scope,
                            StartedAt = now,
                            EndedAt = null,
                            AssignedByEmployeeId = caller.EmployeeId,
                            Reason = reason,
                            CreatedAt = now,
                        });
                    }

                    database.Set<EmployeeStatusHistory>().Add(new EmployeeStatusHistory(
                        Guid.NewGuid(),
                        employeeId,
                        EmploymentStatus.Deactivated,
                        EmploymentStatus.Active,
                        reason,
                        caller.EmployeeId,
                        now,
                        operationId));

                    var reactivateResult = await CommitMutationAsync(
                        employeeId,
                        EmploymentPortalOperationTypes.Reactivate,
                        caller.EmployeeId,
                        reason,
                        before,
                        correlationId,
                        now,
                        cancellationToken,
                        operationId,
                        reactivateFingerprint);
                    if (reactivateTransaction is not null)
                    {
                        if (reactivateResult is EmploymentPortalMutationResult.Success)
                        {
                            await reactivateTransaction.CommitAsync(cancellationToken);
                        }
                        else
                        {
                            await reactivateTransaction.RollbackAsync(cancellationToken);
                            database.ChangeTracker.Clear();
                        }
                    }

                    return reactivateResult;
                }
                catch
                {
                    if (reactivateTransaction is not null)
                    {
                        await reactivateTransaction.RollbackAsync(cancellationToken);
                        database.ChangeTracker.Clear();
                    }

                    throw;
                }
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> PromoteAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalPromoteDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error)
                    || !EmploymentPortalAggregateValidation.TryNormalizeJobTitle(document.JobTitle, out var jobTitle, out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var promoteFingerprint = EmploymentPortalCorrelationFingerprint.BuildPromote(jobTitle);
                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.Promote,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    promoteFingerprint,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                if (employee.EmploymentStatus != EmploymentStatus.Active)
                {
                    return new EmploymentPortalMutationResult.Invalid("Only Active employees may be promoted.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var effectiveAt = await ResolveMutationEffectiveAtAsync(
                    now,
                    employeeId,
                    EffectiveFacetKinds.Jobs,
                    cancellationToken);
                await EndActiveJobsAsync(employeeId, effectiveAt, cancellationToken);
                database.Set<EmployeeJobAssignment>().Add(new EmployeeJobAssignment
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = employeeId,
                    JobTitle = jobTitle,
                    StartedAt = effectiveAt,
                    EndedAt = null,
                    ChangeReason = reason,
                    AssignedByEmployeeId = caller.EmployeeId,
                    CreatedAt = now,
                });
                employee.UpdatedAt = now;
                return await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.Promote,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken,
                    fingerprint: promoteFingerprint);
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> TransferAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalTransferDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var transferFingerprint = EmploymentPortalCorrelationFingerprint.BuildTransfer(document.DepartmentId);
                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.Transfer,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    transferFingerprint,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                if (employee.EmploymentStatus != EmploymentStatus.Active)
                {
                    return new EmploymentPortalMutationResult.Invalid("Only Active employees may be transferred.");
                }

                var departmentOk = await database.Set<Department>().AsNoTracking()
                    .AnyAsync(department => department.Id == document.DepartmentId && department.IsActive, cancellationToken);
                if (!departmentOk)
                {
                    return new EmploymentPortalMutationResult.ValidationFailed("The department is invalid.");
                }

                if (await HasAdministrationOrCeoRoleAsync(employeeId, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "Administration and CEO employees must not have an active department.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var effectiveAt = await ResolveMutationEffectiveAtAsync(
                    now,
                    employeeId,
                    EffectiveFacetKinds.Departments | EffectiveFacetKinds.HeadRoles,
                    cancellationToken);

                await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    // enforce_head_department_membership: Head must end before department membership.
                    // EF batches department updates before role updates, so persist Head ends first.
                    var hadHead = await EndActiveHeadAssignmentsAsync(employeeId, effectiveAt, cancellationToken);
                    if (hadHead)
                    {
                        await database.SaveChangesAsync(cancellationToken);

                        if (await HasActiveHeadForDepartmentAsync(
                                document.DepartmentId,
                                excludingEmployeeId: employeeId,
                                cancellationToken))
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            database.ChangeTracker.Clear();
                            return new EmploymentPortalMutationResult.Invalid(
                                "The destination department already has an active HeadOfDepartment.");
                        }
                    }

                    await EndActiveDepartmentsAsync(employeeId, effectiveAt, cancellationToken);
                    database.Set<EmployeeDepartmentMembership>().Add(new EmployeeDepartmentMembership
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = employeeId,
                        DepartmentId = document.DepartmentId,
                        StartedAt = effectiveAt,
                        EndedAt = null,
                        AssignedByEmployeeId = caller.EmployeeId,
                        ChangeReason = reason,
                        CreatedAt = now,
                    });

                    if (hadHead)
                    {
                        var headRoleId = await database.Set<Role>().AsNoTracking()
                            .Where(role => role.Code == RoleCodes.HeadOfDepartment)
                            .Select(role => role.Id)
                            .SingleOrDefaultAsync(cancellationToken);
                        if (headRoleId == Guid.Empty)
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            return new EmploymentPortalMutationResult.ValidationFailed(
                                "HeadOfDepartment role catalog entry is missing.");
                        }

                        // Persist destination department before re-assigning Head scope.
                        await database.SaveChangesAsync(cancellationToken);

                        database.Set<EmployeeRoleAssignment>().Add(new EmployeeRoleAssignment
                        {
                            Id = Guid.NewGuid(),
                            EmployeeId = employeeId,
                            RoleId = headRoleId,
                            ScopeDepartmentId = document.DepartmentId,
                            StartedAt = effectiveAt,
                            EndedAt = null,
                            AssignedByEmployeeId = caller.EmployeeId,
                            Reason = reason,
                            CreatedAt = now,
                        });
                    }

                    employee.UpdatedAt = now;
                    var result = await CommitMutationAsync(
                        employeeId,
                        EmploymentPortalOperationTypes.Transfer,
                        caller.EmployeeId,
                        reason,
                        before,
                        correlationId,
                        now,
                        cancellationToken,
                        fingerprint: transferFingerprint);
                    if (result is EmploymentPortalMutationResult.Success)
                    {
                        await transaction.CommitAsync(cancellationToken);
                    }
                    else
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        database.ChangeTracker.Clear();
                    }

                    return result;
                }
                catch
                {
                    await transaction.RollbackAsync(cancellationToken);
                    database.ChangeTracker.Clear();
                    throw;
                }
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> RevokeDepartmentAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.RevokeDepartment,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    fingerprint: null,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                var activeDepartment = await database.Set<EmployeeDepartmentMembership>()
                    .SingleOrDefaultAsync(
                        membership => membership.EmployeeId == employeeId && membership.EndedAt == null,
                        cancellationToken);
                if (activeDepartment is null)
                {
                    return new EmploymentPortalMutationResult.Invalid("The employee has no active department membership.");
                }

                if (await RequiresDepartmentAsync(employeeId, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "Employee and HeadOfDepartment require an active department.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var effectiveAt = EmploymentPortalEffectiveTime.Resolve(now, activeDepartment.StartedAt);
                activeDepartment.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(effectiveAt, activeDepartment.StartedAt);
                activeDepartment.ChangeReason = reason;
                employee.UpdatedAt = now;
                return await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.RevokeDepartment,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken);
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> AssignRoleAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalAssignRoleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error)
                    || !EmploymentPortalFieldNormalization.TryNormalizeRoleCode(document.RoleCode, out var roleCode, out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                if (roleCode == RoleCodes.CEO)
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(
                        "The CEO role may only be assigned through CEO handover.");
                }

                var assignFingerprint = EmploymentPortalCorrelationFingerprint.BuildAssignRole(
                    roleCode,
                    document.ScopeDepartmentId,
                    document.DepartmentId);
                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.AssignRole,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    assignFingerprint,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                var currentDepartmentId = await database.Set<EmployeeDepartmentMembership>().AsNoTracking()
                    .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
                    .Select(membership => (Guid?)membership.DepartmentId)
                    .SingleOrDefaultAsync(cancellationToken);

                var requestedDepartmentId = document.DepartmentId
                    ?? (roleCode == RoleCodes.HeadOfDepartment ? document.ScopeDepartmentId : null);
                if (requestedDepartmentId is Guid requestedDepartment)
                {
                    var departmentExists = await database.Set<Department>().AsNoTracking()
                        .AnyAsync(
                            department => department.Id == requestedDepartment && department.IsActive,
                            cancellationToken);
                    if (!departmentExists)
                    {
                        return new EmploymentPortalMutationResult.ValidationFailed("The department is invalid.");
                    }

                    if (currentDepartmentId is Guid currentDepartment && currentDepartment != requestedDepartment)
                    {
                        return new EmploymentPortalMutationResult.ValidationFailed(
                            "Transfer the employee before assigning a role in another department.");
                    }
                }

                var effectiveDepartmentId = currentDepartmentId ?? requestedDepartmentId;
                var mayRemainGlobalEmployee = roleCode == RoleCodes.Employee
                    && effectiveDepartmentId is null
                    && await HasAdministrationOrCeoRoleAsync(employeeId, cancellationToken);

                var requestedScope = roleCode == RoleCodes.HeadOfDepartment ? effectiveDepartmentId : null;
                var plan = new[] { new EmploymentPortalRoleAssignmentInput(roleCode, requestedScope) };
                if (!EmploymentPortalAggregateValidation.TryValidateRolePlan(
                        plan,
                        effectiveDepartmentId,
                        allowCeoRole: false,
                        out var normalized,
                        out error))
                {
                    // Administration/CEO forbid department; Employee/Head require it — validate against current membership.
                    if (mayRemainGlobalEmployee)
                    {
                        normalized = plan;
                    }
                    else if (roleCode is RoleCodes.Administration)
                    {
                        if (effectiveDepartmentId is not null || document.ScopeDepartmentId is not null)
                        {
                            return new EmploymentPortalMutationResult.ValidationFailed(
                                "Administration must not have an active department or scope.");
                        }
                    }
                    else if (roleCode is RoleCodes.Employee or RoleCodes.HeadOfDepartment)
                    {
                        if (effectiveDepartmentId is null)
                        {
                            return new EmploymentPortalMutationResult.ValidationFailed(
                                "Employee and HeadOfDepartment require an active department.");
                        }

                        if (roleCode == RoleCodes.HeadOfDepartment
                            && document.ScopeDepartmentId is Guid scope
                            && scope != effectiveDepartmentId)
                        {
                            return new EmploymentPortalMutationResult.ValidationFailed(
                                "HeadOfDepartment scope must equal the active department.");
                        }
                    }
                    else
                    {
                        return new EmploymentPortalMutationResult.ValidationFailed(error);
                    }

                    normalized = plan;
                }

                var roleCatalog = await LoadRoleCatalogAsync(cancellationToken);
                if (!roleCatalog.TryGetValue(roleCode, out var roleId))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed("The role code is invalid.");
                }

                var alreadyActive = await database.Set<EmployeeRoleAssignment>().AsNoTracking()
                    .AnyAsync(
                        assignment =>
                            assignment.EmployeeId == employeeId
                            && assignment.RoleId == roleId
                            && assignment.EndedAt == null,
                        cancellationToken);
                if (alreadyActive)
                {
                    return new EmploymentPortalMutationResult.Invalid("The role is already active for this employee.");
                }

                var scopeDepartmentId = normalized[0].ScopeDepartmentId
                    ?? (roleCode == RoleCodes.HeadOfDepartment ? effectiveDepartmentId : null);
                if (roleCode == RoleCodes.HeadOfDepartment
                    && scopeDepartmentId is Guid headScope
                    && await HasActiveHeadForDepartmentAsync(headScope, excludingEmployeeId: null, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "The destination department already has an active HeadOfDepartment.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                await using var transaction = currentDepartmentId is null && effectiveDepartmentId is not null
                    ? await database.Database.BeginTransactionAsync(cancellationToken)
                    : null;
                if (currentDepartmentId is null && effectiveDepartmentId is Guid newDepartmentId)
                {
                    database.Set<EmployeeDepartmentMembership>().Add(new EmployeeDepartmentMembership
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = employeeId,
                        DepartmentId = newDepartmentId,
                        StartedAt = now,
                        AssignedByEmployeeId = caller.EmployeeId,
                        ChangeReason = reason,
                        CreatedAt = now,
                    });
                    await database.SaveChangesAsync(cancellationToken);
                }

                database.Set<EmployeeRoleAssignment>().Add(new EmployeeRoleAssignment
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = employeeId,
                    RoleId = roleId,
                    ScopeDepartmentId = scopeDepartmentId,
                    StartedAt = now,
                    EndedAt = null,
                    AssignedByEmployeeId = caller.EmployeeId,
                    Reason = reason,
                    CreatedAt = now,
                });
                employee.UpdatedAt = now;
                var result = await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.AssignRole,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken,
                    fingerprint: assignFingerprint);
                if (transaction is not null)
                {
                    if (result is EmploymentPortalMutationResult.Success)
                    {
                        await transaction.CommitAsync(cancellationToken);
                    }
                    else
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        database.ChangeTracker.Clear();
                    }
                }

                return result;
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> RevokeRoleAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        string roleCode,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error)
                    || !EmploymentPortalFieldNormalization.TryNormalizeRoleCode(roleCode, out var normalizedRole, out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                if (normalizedRole == RoleCodes.CEO)
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "The CEO role may only be revoked through CEO handover.");
                }

                var revokeFingerprint = EmploymentPortalCorrelationFingerprint.BuildRevokeRole(normalizedRole);
                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.RevokeRole,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    revokeFingerprint,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                var roleCatalog = await LoadRoleCatalogAsync(cancellationToken);
                if (!roleCatalog.TryGetValue(normalizedRole, out var roleId))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed("The role code is invalid.");
                }

                var assignment = await database.Set<EmployeeRoleAssignment>()
                    .SingleOrDefaultAsync(
                        candidate =>
                            candidate.EmployeeId == employeeId
                            && candidate.RoleId == roleId
                            && candidate.EndedAt == null,
                        cancellationToken);
                if (assignment is null)
                {
                    return new EmploymentPortalMutationResult.Invalid("The role is not active for this employee.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var effectiveAt = EmploymentPortalEffectiveTime.Resolve(now, assignment.StartedAt);
                assignment.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(effectiveAt, assignment.StartedAt);
                assignment.Reason = reason;
                employee.UpdatedAt = now;
                return await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.RevokeRole,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken,
                    fingerprint: revokeFingerprint);
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> AssignCommitteeMembershipAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalCommitteeAssignDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var committeeAssignFingerprint = EmploymentPortalCorrelationFingerprint.BuildCommitteeAssign(
                    document.OrganizationalGroupId);
                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.CommitteeChange,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    committeeAssignFingerprint,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var result = await committeeMemberships.AssignAsync(
                    new OrganizationalGroupMembershipAssignCommand(
                        caller.EmployeeId,
                        employeeId,
                        document.OrganizationalGroupId,
                        reason,
                        now),
                    cancellationToken);
                switch (result)
                {
                    case OrganizationalGroupMembershipMutationResult.ValidationFailed failed:
                        return new EmploymentPortalMutationResult.ValidationFailed(failed.Detail);
                    case OrganizationalGroupMembershipMutationResult.NotFound:
                        return new EmploymentPortalMutationResult.NotFound();
                    case OrganizationalGroupMembershipMutationResult.AlreadyActive:
                        return new EmploymentPortalMutationResult.Invalid(
                            "The committee membership is already active.");
                }

                employee.UpdatedAt = now;
                return await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.CommitteeChange,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken,
                    fingerprint: committeeAssignFingerprint);
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> RevokeCommitteeMembershipAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        Guid membershipId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var committeeRevokeFingerprint = EmploymentPortalCorrelationFingerprint.BuildCommitteeRevoke(
                    membershipId);
                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.CommitteeChange,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    committeeRevokeFingerprint,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var membershipStartedAt = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
                    .Where(membership =>
                        membership.Id == membershipId
                        && membership.EmployeeId == employeeId
                        && membership.EndedAt == null)
                    .Select(membership => (DateTimeOffset?)membership.StartedAt)
                    .SingleOrDefaultAsync(cancellationToken);
                var effectiveAt = membershipStartedAt is DateTimeOffset started
                    ? EmploymentPortalEffectiveTime.Resolve(now, started)
                    : now;
                var result = await committeeMemberships.RevokeAsync(
                    new OrganizationalGroupMembershipRevokeCommand(
                        caller.EmployeeId,
                        employeeId,
                        membershipId,
                        reason,
                        effectiveAt),
                    cancellationToken);
                switch (result)
                {
                    case OrganizationalGroupMembershipMutationResult.ValidationFailed failed:
                        return new EmploymentPortalMutationResult.ValidationFailed(failed.Detail);
                    case OrganizationalGroupMembershipMutationResult.NotFound:
                        return new EmploymentPortalMutationResult.NotFound();
                    case OrganizationalGroupMembershipMutationResult.AlreadyEnded:
                        return new EmploymentPortalMutationResult.Invalid(
                            "The committee membership is already ended.");
                }

                employee.UpdatedAt = now;
                return await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.CommitteeChange,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken,
                    fingerprint: committeeRevokeFingerprint);
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> HandoverCeoAsync(
        CurrentEmployeeAuthorizationContext caller,
        EmploymentPortalCeoHandoverDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(
            caller,
            resourceEmployeeId: null,
            async () =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error)
                    || !EmploymentPortalAggregateValidation.TryNormalizeJobTitle(
                        document.OutgoingJobTitle,
                        out var outgoingJobTitle,
                        out error)
                    || !EmploymentPortalAggregateValidation.TryValidateRolePlan(
                        document.OutgoingRoleAssignments,
                        document.OutgoingDepartmentId,
                        allowCeoRole: false,
                        out var outgoingRoles,
                        out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                if (outgoingRoles.Any(role => role.RoleCode == RoleCodes.CEO))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(
                        "Outgoing post-handover roles must not contain CEO.");
                }

                var handoverFingerprint = EmploymentPortalCorrelationFingerprint.BuildCeoHandover(
                    document.IncomingEmployeeId,
                    outgoingJobTitle,
                    document.OutgoingDepartmentId,
                    outgoingRoles.Select(role => role.RoleCode));
                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.CeoHandover,
                    document.IncomingEmployeeId,
                    caller.EmployeeId,
                    reason,
                    handoverFingerprint,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (document.IncomingEmployeeId == caller.EmployeeId)
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(
                        "Incoming CEO must differ from the outgoing CEO.");
                }

                var outgoing = await database.Set<Employee>()
                    .SingleOrDefaultAsync(employee => employee.Id == caller.EmployeeId, cancellationToken);
                var incoming = await database.Set<Employee>()
                    .SingleOrDefaultAsync(employee => employee.Id == document.IncomingEmployeeId, cancellationToken);
                if (outgoing is null || incoming is null)
                {
                    return new EmploymentPortalMutationResult.NotFound();
                }

                if (outgoing.RowVersion != document.OutgoingRowVersion
                    || incoming.RowVersion != document.IncomingRowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                if (outgoing.EmploymentStatus != EmploymentStatus.Active
                    || incoming.EmploymentStatus != EmploymentStatus.Active)
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "Both outgoing and incoming employees must be Active.");
                }

                if (!await IsActiveCeoEmployeeAsync(outgoing.Id, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Denied();
                }

                if (!await identityCredentials.HasActiveCredentialAsync(incoming.Id, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "Incoming CEO requires an active Identity credential.");
                }

                var incomingHasDepartment = await database.Set<EmployeeDepartmentMembership>().AsNoTracking()
                    .AnyAsync(
                        membership => membership.EmployeeId == incoming.Id && membership.EndedAt == null,
                        cancellationToken);
                if (incomingHasDepartment)
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "Incoming CEO must not have an active department membership.");
                }

                var incomingHasHead = await (
                    from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
                    join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
                    where assignment.EmployeeId == incoming.Id
                          && assignment.EndedAt == null
                          && role.Code == RoleCodes.HeadOfDepartment
                    select assignment.Id).AnyAsync(cancellationToken);
                if (incomingHasHead)
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "Incoming CEO must not have an active HeadOfDepartment role.");
                }

                if (document.OutgoingDepartmentId is Guid departmentId)
                {
                    var departmentOk = await database.Set<Department>().AsNoTracking()
                        .AnyAsync(department => department.Id == departmentId && department.IsActive, cancellationToken);
                    if (!departmentOk)
                    {
                        return new EmploymentPortalMutationResult.ValidationFailed("The department is invalid.");
                    }
                }

                var roleCatalog = await LoadRoleCatalogAsync(cancellationToken);
                if (!TryResolveRoleIds(outgoingRoles, roleCatalog, out var outgoingRolePairs, out error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                if (!roleCatalog.TryGetValue(RoleCodes.CEO, out var ceoRoleId))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed("CEO role catalog entry is missing.");
                }

                var outgoingHead = outgoingRoles.FirstOrDefault(
                    role => role.RoleCode == RoleCodes.HeadOfDepartment);
                if (outgoingHead is not null
                    && outgoingHead.ScopeDepartmentId is Guid outgoingHeadScope
                    && await HasActiveHeadForDepartmentAsync(
                        outgoingHeadScope,
                        excludingEmployeeId: null,
                        cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        "The destination department already has an active HeadOfDepartment.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, incoming.Id, cancellationToken);
                var now = timeProvider.GetUtcNow();
                var outgoingEffectiveAt = await ResolveMutationEffectiveAtAsync(
                    now,
                    outgoing.Id,
                    EffectiveFacetKinds.Jobs
                    | EffectiveFacetKinds.Departments
                    | EffectiveFacetKinds.Roles,
                    cancellationToken);
                var incomingEffectiveAt = await ResolveMutationEffectiveAtAsync(
                    now,
                    incoming.Id,
                    EffectiveFacetKinds.Roles,
                    cancellationToken,
                    excludeRoleId: ceoRoleId);
                var effectiveAt = outgoingEffectiveAt > incomingEffectiveAt
                    ? outgoingEffectiveAt
                    : incomingEffectiveAt;

                await using var handoverTransaction = await database.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    var outgoingCeoRole = await database.Set<EmployeeRoleAssignment>()
                        .SingleOrDefaultAsync(
                            assignment =>
                                assignment.EmployeeId == outgoing.Id
                                && assignment.RoleId == ceoRoleId
                                && assignment.EndedAt == null,
                            cancellationToken);
                    if (outgoingCeoRole is null)
                    {
                        await handoverTransaction.RollbackAsync(cancellationToken);
                        return new EmploymentPortalMutationResult.Invalid("Outgoing employee is not the active CEO.");
                    }

                    outgoingCeoRole.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(effectiveAt, outgoingCeoRole.StartedAt);
                    outgoingCeoRole.Reason = reason;

                    await EndActiveJobsAsync(outgoing.Id, effectiveAt, cancellationToken);
                    await EndActiveNonCeoRolesAsync(outgoing.Id, ceoRoleId, effectiveAt, cancellationToken);
                    await EndActiveDepartmentsAsync(outgoing.Id, effectiveAt, cancellationToken);

                    database.Set<EmployeeJobAssignment>().Add(new EmployeeJobAssignment
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = outgoing.Id,
                        JobTitle = outgoingJobTitle,
                        StartedAt = effectiveAt,
                        EndedAt = null,
                        ChangeReason = reason,
                        AssignedByEmployeeId = caller.EmployeeId,
                        CreatedAt = now,
                    });

                    if (document.OutgoingDepartmentId is Guid outgoingDepartmentId)
                    {
                        database.Set<EmployeeDepartmentMembership>().Add(new EmployeeDepartmentMembership
                        {
                            Id = Guid.NewGuid(),
                            EmployeeId = outgoing.Id,
                            DepartmentId = outgoingDepartmentId,
                            StartedAt = effectiveAt,
                            EndedAt = null,
                            AssignedByEmployeeId = caller.EmployeeId,
                            ChangeReason = reason,
                            CreatedAt = now,
                        });
                    }

                    if (outgoingHead is not null && document.OutgoingDepartmentId is not null)
                    {
                        await database.SaveChangesAsync(cancellationToken);
                    }

                    foreach (var (roleId, scope) in outgoingRolePairs)
                    {
                        database.Set<EmployeeRoleAssignment>().Add(new EmployeeRoleAssignment
                        {
                            Id = Guid.NewGuid(),
                            EmployeeId = outgoing.Id,
                            RoleId = roleId,
                            ScopeDepartmentId = scope,
                            StartedAt = effectiveAt,
                            EndedAt = null,
                            AssignedByEmployeeId = caller.EmployeeId,
                            Reason = reason,
                            CreatedAt = now,
                        });
                    }

                    // Keep incoming current job title; only end non-CEO roles and assign CEO.
                    await EndActiveNonCeoRolesAsync(incoming.Id, ceoRoleId, effectiveAt, cancellationToken);

                    database.Set<EmployeeRoleAssignment>().Add(new EmployeeRoleAssignment
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = incoming.Id,
                        RoleId = ceoRoleId,
                        ScopeDepartmentId = null,
                        StartedAt = effectiveAt,
                        EndedAt = null,
                        AssignedByEmployeeId = caller.EmployeeId,
                        Reason = reason,
                        CreatedAt = now,
                    });

                    outgoing.UpdatedAt = now;
                    incoming.UpdatedAt = now;

                    var handoverResult = await CommitMutationAsync(
                        incoming.Id,
                        EmploymentPortalOperationTypes.CeoHandover,
                        caller.EmployeeId,
                        reason,
                        before,
                        correlationId,
                        now,
                        cancellationToken,
                        fingerprint: handoverFingerprint);
                    if (handoverResult is EmploymentPortalMutationResult.Success)
                    {
                        await handoverTransaction.CommitAsync(cancellationToken);
                    }
                    else
                    {
                        await handoverTransaction.RollbackAsync(cancellationToken);
                        database.ChangeTracker.Clear();
                    }

                    return handoverResult;
                }
                catch
                {
                    await handoverTransaction.RollbackAsync(cancellationToken);
                    database.ChangeTracker.Clear();
                    throw;
                }
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> AddStrikeAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.Strike,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    fingerprint: null,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                database.Set<EmployeeStrike>().Add(new EmployeeStrike
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = employeeId,
                    Reason = reason,
                    IssuedByEmployeeId = caller.EmployeeId,
                    IssuedAt = now,
                    CreatedAt = now,
                });
                employee.UpdatedAt = now;
                return await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.Strike,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken);
            },
            cancellationToken);

    public Task<EmploymentPortalMutationResult> RemoveStrikeAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        Guid strikeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var replay = await TryCorrelationReplayAsync(
                    correlationId,
                    EmploymentPortalOperationTypes.RemoveStrike,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    fingerprint: null,
                    cancellationToken);
                if (replay is not null)
                {
                    return replay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                var strike = await database.Set<EmployeeStrike>()
                    .SingleOrDefaultAsync(
                        candidate => candidate.Id == strikeId
                                     && candidate.EmployeeId == employeeId
                                     && candidate.RemovedAt == null,
                        cancellationToken);
                if (strike is null)
                {
                    return new EmploymentPortalMutationResult.Invalid("The strike does not exist for this employee.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                // Append-only data model: strikes are never hard-deleted, only marked removed.
                strike.RemovedAt = now;
                strike.RemovedByEmployeeId = caller.EmployeeId;
                strike.RemovalReason = reason;
                employee.UpdatedAt = now;
                return await CommitMutationAsync(
                    employeeId,
                    EmploymentPortalOperationTypes.RemoveStrike,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken);
            },
            cancellationToken);

    public async Task AppendAccessDeniedAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid? resourceEmployeeId,
        CancellationToken cancellationToken = default)
    {
        var resourceType = resourceEmployeeId is null
            ? EmploymentPortalAuditCodes.ResourceTypePortal
            : EmploymentPortalAuditCodes.ResourceTypeEmployee;
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                caller.EmployeeId,
                EmploymentPortalAuditCodes.ModuleCode,
                EmploymentPortalAuditCodes.EmploymentPortalAccessDenied,
                resourceType,
                resourceEmployeeId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    private Task<EmploymentPortalMutationResult> MutateLifecycleStatusAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        EmploymentPortalLifecycleDocument document,
        Guid correlationId,
        Guid operationId,
        string operationType,
        EmploymentStatus requiredFrom,
        EmploymentStatus toStatus,
        bool requireIdentityCredential,
        Action<Employee, DateTimeOffset>? beforeTransition,
        Action<Employee, DateTimeOffset>? afterTransition,
        CancellationToken cancellationToken) =>
        MutateTargetAsync(
            caller,
            employeeId,
            async employee =>
            {
                ArgumentNullException.ThrowIfNull(document);
                if (!EmploymentPortalAggregateValidation.TryNormalizeReason(document.Reason, out var reason, out var error))
                {
                    return new EmploymentPortalMutationResult.ValidationFailed(error);
                }

                var correlationReplay = await TryCorrelationReplayAsync(
                    correlationId,
                    operationType,
                    employeeId,
                    caller.EmployeeId,
                    reason,
                    fingerprint: null,
                    cancellationToken);
                if (correlationReplay is not null)
                {
                    return correlationReplay;
                }

                var operationReplay = await TryStatusOperationReplayAsync(
                    operationId,
                    employeeId,
                    requiredFrom,
                    toStatus,
                    cancellationToken);
                if (operationReplay is not null)
                {
                    return operationReplay;
                }

                if (employee.RowVersion != document.RowVersion)
                {
                    return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
                }

                if (employee.EmploymentStatus != requiredFrom)
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        $"Employee must be {requiredFrom} to perform {operationType}.");
                }

                if (requireIdentityCredential
                    && !await identityCredentials.HasActiveCredentialAsync(employeeId, cancellationToken))
                {
                    return new EmploymentPortalMutationResult.Invalid(
                        $"{operationType} requires an active Identity credential.");
                }

                var before = await EmploymentPortalMapping.BuildSnapshotAsync(database, employeeId, cancellationToken);
                var now = timeProvider.GetUtcNow();
                beforeTransition?.Invoke(employee, now);
                var previous = employee.EmploymentStatus;
                employee.EmploymentStatus = toStatus;
                afterTransition?.Invoke(employee, now);
                employee.UpdatedAt = now;

                database.Set<EmployeeStatusHistory>().Add(new EmployeeStatusHistory(
                    Guid.NewGuid(),
                    employeeId,
                    previous,
                    toStatus,
                    reason,
                    caller.EmployeeId,
                    now,
                    operationId));

                return await CommitMutationAsync(
                    employeeId,
                    operationType,
                    caller.EmployeeId,
                    reason,
                    before,
                    correlationId,
                    now,
                    cancellationToken,
                    operationId);
            },
            cancellationToken);

    private async Task<EmploymentPortalMutationResult> MutateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid? resourceEmployeeId,
        Func<Task<EmploymentPortalMutationResult>> action,
        CancellationToken cancellationToken)
    {
        if (!EmploymentPortalAuthorization.IsActiveCeo(caller))
        {
            await AppendAccessDeniedAsync(caller, resourceEmployeeId, cancellationToken);
            return new EmploymentPortalMutationResult.Denied();
        }

        return await action();
    }

    private Task<EmploymentPortalMutationResult> MutateTargetAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid employeeId,
        Func<Employee, Task<EmploymentPortalMutationResult>> action,
        CancellationToken cancellationToken) =>
        MutateAsync(
            caller,
            employeeId,
            async () =>
            {
                var employee = await database.Set<Employee>()
                    .SingleOrDefaultAsync(candidate => candidate.Id == employeeId, cancellationToken);
                if (employee is null)
                {
                    return new EmploymentPortalMutationResult.NotFound();
                }

                return await action(employee);
            },
            cancellationToken);

    private async Task<EmploymentPortalMutationResult?> TryCorrelationReplayAsync(
        Guid correlationId,
        string operationType,
        Guid? expectedTargetEmployeeId,
        Guid actorEmployeeId,
        string reason,
        string? fingerprint,
        CancellationToken cancellationToken)
    {
        var existing = await database.Set<EmploymentChangeSet>().AsNoTracking()
            .SingleOrDefaultAsync(changeSet => changeSet.CorrelationId == correlationId, cancellationToken);
        if (existing is null)
        {
            return null;
        }

        var identical =
            string.Equals(existing.OperationType, operationType, StringComparison.Ordinal)
            && string.Equals(existing.Reason ?? string.Empty, reason, StringComparison.Ordinal)
            && (expectedTargetEmployeeId is null || existing.TargetEmployeeId == expectedTargetEmployeeId)
            && (existing.PerformedByEmployeeId == actorEmployeeId
                || (string.Equals(operationType, EmploymentPortalOperationTypes.CeoHandover, StringComparison.Ordinal)
                    && existing.TargetEmployeeId == actorEmployeeId));

        if (identical && !string.IsNullOrEmpty(fingerprint))
        {
            var afterSnapshot = JsonSerializer.Deserialize<EmploymentAuditSnapshot>(
                existing.AfterSnapshot,
                SnapshotJsonOptions);
            if (afterSnapshot is null)
            {
                identical = false;
            }
            else
            {
                var view = new EmploymentPortalCorrelationFingerprint.SnapshotView(
                    afterSnapshot.EmployeeNumber,
                    afterSnapshot.DisplayName,
                    afterSnapshot.WorkEmail,
                    afterSnapshot.JobTitle,
                    afterSnapshot.DepartmentId,
                    afterSnapshot.RoleCodes ?? Array.Empty<string>(),
                    afterSnapshot.OrganizationalGroupIds ?? Array.Empty<Guid>());

                identical = EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
                    operationType,
                    fingerprint,
                    view);

                if (identical
                    && EmploymentPortalCorrelationFingerprint.TryParseCommitteeRevokeMembershipId(
                        fingerprint,
                        out var membershipId))
                {
                    identical = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
                        .AnyAsync(
                            membership => membership.Id == membershipId && membership.EndedAt != null,
                            cancellationToken);
                }

                if (identical
                    && EmploymentPortalCorrelationFingerprint.RequiresLiveOutgoingCeoFacetCheck(
                        operationType,
                        fingerprint))
                {
                    var outgoingId = existing.PerformedByEmployeeId;
                    var liveJobTitle = await database.Set<EmployeeJobAssignment>().AsNoTracking()
                        .Where(job => job.EmployeeId == outgoingId && job.EndedAt == null)
                        .Select(job => job.JobTitle)
                        .SingleOrDefaultAsync(cancellationToken);
                    var liveDepartmentId = await database.Set<EmployeeDepartmentMembership>().AsNoTracking()
                        .Where(membership => membership.EmployeeId == outgoingId && membership.EndedAt == null)
                        .Select(membership => (Guid?)membership.DepartmentId)
                        .SingleOrDefaultAsync(cancellationToken);
                    var liveRoleCodes = await (
                        from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
                        join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
                        where assignment.EmployeeId == outgoingId && assignment.EndedAt == null
                        orderby role.Code
                        select role.Code).ToListAsync(cancellationToken);

                    identical = EmploymentPortalCorrelationFingerprint.MatchesOutgoingCeoFacets(
                        fingerprint,
                        liveJobTitle,
                        liveDepartmentId,
                        liveRoleCodes);

                    if (identical
                        && fingerprint.Split('|') is { Length: > 0 } segments
                        && Guid.TryParse(segments[0], out var incomingId))
                    {
                        identical = existing.TargetEmployeeId == incomingId;
                    }
                }
            }
        }

        if (!identical)
        {
            return new EmploymentPortalMutationResult.Conflict(
                "Correlation id was already used for a different employment operation.");
        }

        var detail = await EmploymentPortalMapping.LoadDetailAsync(
            database,
            identityCredentials,
            existing.TargetEmployeeId,
            cancellationToken);
        return detail is null
            ? new EmploymentPortalMutationResult.Conflict("Correlation replay target could not be loaded.")
            : new EmploymentPortalMutationResult.Success(detail);
    }

    private async Task<EmploymentPortalMutationResult?> TryStatusOperationReplayAsync(
        Guid operationId,
        Guid? expectedEmployeeId,
        EmploymentStatus? expectedPrevious,
        EmploymentStatus expectedNew,
        CancellationToken cancellationToken)
    {
        var existing = await database.Set<EmployeeStatusHistory>().AsNoTracking()
            .SingleOrDefaultAsync(history => history.OperationId == operationId, cancellationToken);
        if (existing is null)
        {
            return null;
        }

        var identical =
            (expectedEmployeeId is null || existing.EmployeeId == expectedEmployeeId)
            && existing.NewStatus == expectedNew
            && (expectedPrevious is null || existing.PreviousStatus == expectedPrevious);
        if (!identical)
        {
            return new EmploymentPortalMutationResult.Conflict(
                "Operation id was already used for a different status transition.");
        }

        var detail = await EmploymentPortalMapping.LoadDetailAsync(
            database,
            identityCredentials,
            existing.EmployeeId,
            cancellationToken);
        return detail is null
            ? new EmploymentPortalMutationResult.Conflict("Operation replay target could not be loaded.")
            : new EmploymentPortalMutationResult.Success(detail);
    }

    private async Task<EmploymentPortalMutationResult> CommitMutationAsync(
        Guid employeeId,
        string operationType,
        Guid actorEmployeeId,
        string reason,
        EmploymentAuditSnapshot before,
        Guid correlationId,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        Guid? operationId = null,
        string? fingerprint = null)
    {
        var after = await BuildTrackedAfterSnapshotAsync(employeeId, cancellationToken);
        database.Set<EmploymentChangeSet>().Add(new EmploymentChangeSet(
            Guid.NewGuid(),
            employeeId,
            operationType,
            actorEmployeeId,
            reason,
            before,
            after,
            correlationId,
            now));

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            database.ChangeTracker.Clear();
            return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, ChangeSetCorrelationUniqueConstraint))
        {
            database.ChangeTracker.Clear();
            var replay = await TryCorrelationReplayAsync(
                correlationId,
                operationType,
                employeeId,
                actorEmployeeId,
                reason,
                fingerprint,
                cancellationToken);
            return replay ?? new EmploymentPortalMutationResult.Conflict(
                "Correlation id was already used for a different employment operation.");
        }
        catch (DbUpdateException ex) when (operationId is not null
                                           && IsUniqueViolation(ex, StatusHistoryOperationUniqueConstraint))
        {
            database.ChangeTracker.Clear();
            var replay = await TryStatusOperationReplayAsync(
                operationId.Value,
                employeeId,
                expectedPrevious: null,
                expectedNew: Enum.Parse<EmploymentStatus>(
                    (await database.Set<Employee>().AsNoTracking()
                        .Where(employee => employee.Id == employeeId)
                        .Select(employee => employee.EmploymentStatus)
                        .SingleAsync(cancellationToken)).ToString()),
                cancellationToken);
            return replay ?? new EmploymentPortalMutationResult.Conflict(
                "Operation id was already used for a different status transition.");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "ux_employee_role_assignments_active_head_department"))
        {
            database.ChangeTracker.Clear();
            return new EmploymentPortalMutationResult.Invalid(
                "The destination department already has an active HeadOfDepartment.");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "ux_employee_role_assignments_single_active_ceo"))
        {
            database.ChangeTracker.Clear();
            return new EmploymentPortalMutationResult.Invalid(
                "Exactly one active CEO is required; the role assignment conflicts with the current CEO.");
        }

        var detail = await EmploymentPortalMapping.LoadDetailAsync(
            database,
            identityCredentials,
            employeeId,
            cancellationToken);
        return detail is null
            ? new EmploymentPortalMutationResult.ValidationFailed("Updated employee could not be loaded.")
            : new EmploymentPortalMutationResult.Success(detail);
    }

    /// <summary>
    /// Employee numbers are system-assigned, never client-supplied: sequential "EMP-00001" style, derived from how
    /// many employees exist. The uniqueness check guards the rare race with a concurrent hire; <c>ux_employees_employee_number</c>
    /// (checked in <see cref="SaveCreatedAsync"/>) is the final backstop if every retry collides.
    /// </summary>
    private async Task<string> GenerateEmployeeNumberAsync(CancellationToken cancellationToken)
    {
        const string prefix = "EMP-";
        const int minDigits = 5;
        const int maxAttempts = 20;

        var next = await database.Set<Employee>().AsNoTracking().CountAsync(cancellationToken) + 1;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var candidate = $"{prefix}{next.ToString().PadLeft(minDigits, '0')}";
            var inUse = await database.Set<Employee>().AsNoTracking()
                .AnyAsync(employee => employee.EmployeeNumber == candidate, cancellationToken);
            if (!inUse)
            {
                return candidate;
            }

            next++;
        }

        throw new InvalidOperationException("Could not generate a unique employee number.");
    }

    /// <summary>
    /// The public-profile-route slug (<c>app.a-square.org/{username}</c>), system-assigned from the hire's display
    /// name via <see cref="EmployeeUsernamePolicy"/>. Immutable once set; <c>ux_employees_username</c> is the final
    /// backstop for the rare concurrent-hire race.
    /// </summary>
    private Task<string> GenerateEmployeeUsernameAsync(string displayName, CancellationToken cancellationToken) =>
        EmployeeUsernamePolicy.ResolveUniqueAsync(
            displayName,
            candidate => database.Set<Employee>().AsNoTracking()
                .AnyAsync(employee => employee.Username == candidate, cancellationToken));

    private async Task<EmploymentPortalMutationResult> SaveCreatedAsync(
        Guid employeeId,
        Guid correlationId,
        string operationType,
        Guid actorEmployeeId,
        string reason,
        string fingerprint,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            database.ChangeTracker.Clear();
            return new EmploymentPortalMutationResult.Conflict("The employee was modified by another request.");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, ChangeSetCorrelationUniqueConstraint)
                                           || IsUniqueViolation(ex, StatusHistoryOperationUniqueConstraint)
                                           || IsUniqueViolation(ex, "ux_employees_employee_number")
                                           || IsUniqueViolation(ex, "ux_employees_normalized_work_email")
                                           || IsUniqueViolation(ex, "ux_employee_role_assignments_active_head_department"))
        {
            database.ChangeTracker.Clear();
            if (IsUniqueViolation(ex, ChangeSetCorrelationUniqueConstraint)
                || IsUniqueViolation(ex, StatusHistoryOperationUniqueConstraint))
            {
                if (IsUniqueViolation(ex, ChangeSetCorrelationUniqueConstraint))
                {
                    var correlationReplay = await TryCorrelationReplayAsync(
                        correlationId,
                        operationType,
                        expectedTargetEmployeeId: null,
                        actorEmployeeId,
                        reason,
                        fingerprint,
                        cancellationToken);
                    if (correlationReplay is EmploymentPortalMutationResult.Success success)
                    {
                        return new EmploymentPortalMutationResult.Created(success.Employee);
                    }

                    if (correlationReplay is not null)
                    {
                        return correlationReplay;
                    }
                }

                if (IsUniqueViolation(ex, StatusHistoryOperationUniqueConstraint))
                {
                    var operationReplay = await TryStatusOperationReplayAsync(
                        operationId,
                        expectedEmployeeId: null,
                        EmploymentStatus.PendingOnboarding,
                        EmploymentStatus.PendingOnboarding,
                        cancellationToken);
                    if (operationReplay is EmploymentPortalMutationResult.Success success)
                    {
                        return new EmploymentPortalMutationResult.Created(success.Employee);
                    }

                    if (operationReplay is not null)
                    {
                        return operationReplay;
                    }
                }

                return new EmploymentPortalMutationResult.Conflict(
                    "Correlation or operation id was already used for a different employment operation.");
            }

            if (IsUniqueViolation(ex, "ux_employee_role_assignments_active_head_department"))
            {
                return new EmploymentPortalMutationResult.Invalid(
                    "The destination department already has an active HeadOfDepartment.");
            }

            return new EmploymentPortalMutationResult.Conflict("Employee number or work email is already in use.");
        }

        var detail = await EmploymentPortalMapping.LoadDetailAsync(
            database,
            identityCredentials,
            employeeId,
            cancellationToken);
        return detail is null
            ? new EmploymentPortalMutationResult.ValidationFailed("Created employee could not be loaded.")
            : new EmploymentPortalMutationResult.Created(detail);
    }

    private async Task<EmploymentAuditSnapshot> BuildTrackedAfterSnapshotAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        // Prefer tracked state when present so snapshot matches the pending unit of work.
        // Ended tracked facets must not fall back to AsNoTracking DB reads (still pre-save active).
        var employee = database.ChangeTracker.Entries<Employee>()
            .Select(entry => entry.Entity)
            .FirstOrDefault(candidate => candidate.Id == employeeId)
            ?? await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);

        var trackedJobs = database.ChangeTracker.Entries<EmployeeJobAssignment>()
            .Select(entry => entry.Entity)
            .Where(job => job.EmployeeId == employeeId)
            .ToList();
        string? jobTitle;
        if (trackedJobs.Count > 0)
        {
            jobTitle = trackedJobs
                .Where(job => job.EndedAt == null)
                .Select(job => job.JobTitle)
                .SingleOrDefault();
        }
        else
        {
            jobTitle = await database.Set<EmployeeJobAssignment>().AsNoTracking()
                .Where(job => job.EmployeeId == employeeId && job.EndedAt == null)
                .Select(job => job.JobTitle)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var trackedDepartments = database.ChangeTracker.Entries<EmployeeDepartmentMembership>()
            .Select(entry => entry.Entity)
            .Where(membership => membership.EmployeeId == employeeId)
            .ToList();
        Guid? departmentId;
        if (trackedDepartments.Count > 0)
        {
            departmentId = trackedDepartments
                .Where(membership => membership.EndedAt == null)
                .Select(membership => (Guid?)membership.DepartmentId)
                .SingleOrDefault();
        }
        else
        {
            departmentId = await database.Set<EmployeeDepartmentMembership>().AsNoTracking()
                .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
                .Select(membership => (Guid?)membership.DepartmentId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var roleIds = database.ChangeTracker.Entries<EmployeeRoleAssignment>()
            .Select(entry => entry.Entity)
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .Select(assignment => assignment.RoleId)
            .ToHashSet();
        var persistedRoleIds = await database.Set<EmployeeRoleAssignment>().AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .Select(assignment => assignment.RoleId)
            .ToListAsync(cancellationToken);
        foreach (var roleId in persistedRoleIds)
        {
            roleIds.Add(roleId);
        }

        foreach (var ended in database.ChangeTracker.Entries<EmployeeRoleAssignment>()
                     .Select(entry => entry.Entity)
                     .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt != null))
        {
            roleIds.Remove(ended.RoleId);
        }

        var roleCodes = await database.Set<Role>().AsNoTracking()
            .Where(role => roleIds.Contains(role.Id))
            .OrderBy(role => role.Code)
            .Select(role => role.Code)
            .ToListAsync(cancellationToken);

        var groupIds = database.ChangeTracker.Entries<OrganizationalGroupMembership>()
            .Select(entry => entry.Entity)
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Select(membership => membership.OrganizationalGroupId)
            .ToHashSet();
        var persistedGroups = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Select(membership => membership.OrganizationalGroupId)
            .ToListAsync(cancellationToken);
        foreach (var groupId in persistedGroups)
        {
            groupIds.Add(groupId);
        }

        foreach (var ended in database.ChangeTracker.Entries<OrganizationalGroupMembership>()
                     .Select(entry => entry.Entity)
                     .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt != null))
        {
            groupIds.Remove(ended.OrganizationalGroupId);
        }

        return EmploymentPortalMapping.BuildSnapshotFromState(
            employee,
            jobTitle,
            departmentId,
            roleCodes,
            groupIds.OrderBy(id => id).ToArray());
    }

    private async Task<bool> HasActiveHeadForDepartmentAsync(
        Guid departmentId,
        Guid? excludingEmployeeId,
        CancellationToken cancellationToken) =>
        await (
            from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
            join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
            where assignment.EndedAt == null
                  && role.Code == RoleCodes.HeadOfDepartment
                  && assignment.ScopeDepartmentId == departmentId
                  && (excludingEmployeeId == null || assignment.EmployeeId != excludingEmployeeId)
            select assignment.Id).AnyAsync(cancellationToken);

    [Flags]
    private enum EffectiveFacetKinds
    {
        None = 0,
        Jobs = 1,
        Departments = 2,
        Roles = 4,
        HeadRoles = 8,
        Committee = 16,
    }

    private async Task<DateTimeOffset> ResolveMutationEffectiveAtAsync(
        DateTimeOffset operationNow,
        Guid employeeId,
        EffectiveFacetKinds kinds,
        CancellationToken cancellationToken,
        Guid? excludeRoleId = null)
    {
        var startedAts = new List<DateTimeOffset>();

        if (kinds.HasFlag(EffectiveFacetKinds.Jobs))
        {
            startedAts.AddRange(
                await database.Set<EmployeeJobAssignment>().AsNoTracking()
                    .Where(job => job.EmployeeId == employeeId && job.EndedAt == null)
                    .Select(job => job.StartedAt)
                    .ToListAsync(cancellationToken));
        }

        if (kinds.HasFlag(EffectiveFacetKinds.Departments))
        {
            startedAts.AddRange(
                await database.Set<EmployeeDepartmentMembership>().AsNoTracking()
                    .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
                    .Select(membership => membership.StartedAt)
                    .ToListAsync(cancellationToken));
        }

        if (kinds.HasFlag(EffectiveFacetKinds.Roles))
        {
            var roleQuery = database.Set<EmployeeRoleAssignment>().AsNoTracking()
                .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null);
            if (excludeRoleId is Guid excluded)
            {
                roleQuery = roleQuery.Where(assignment => assignment.RoleId != excluded);
            }

            startedAts.AddRange(await roleQuery.Select(assignment => assignment.StartedAt).ToListAsync(cancellationToken));
        }

        if (kinds.HasFlag(EffectiveFacetKinds.HeadRoles))
        {
            startedAts.AddRange(
                await (
                    from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
                    join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
                    where assignment.EmployeeId == employeeId
                          && assignment.EndedAt == null
                          && role.Code == RoleCodes.HeadOfDepartment
                    select assignment.StartedAt).ToListAsync(cancellationToken));
        }

        if (kinds.HasFlag(EffectiveFacetKinds.Committee))
        {
            startedAts.AddRange(
                await database.Set<OrganizationalGroupMembership>().AsNoTracking()
                    .Where(membership =>
                        membership.EmployeeId == employeeId
                        && membership.EndedAt == null
                        && membership.OrganizationalGroupId
                            == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId)
                    .Select(membership => membership.StartedAt)
                    .ToListAsync(cancellationToken));
        }

        return EmploymentPortalEffectiveTime.Resolve(operationNow, startedAts);
    }

    private async Task EndActiveFacetsAsync(
        Guid employeeId,
        Guid actorEmployeeId,
        string reason,
        DateTimeOffset effectiveAt,
        bool endCommittee,
        CancellationToken cancellationToken)
    {
        await EndActiveJobsAsync(employeeId, effectiveAt, cancellationToken);

        // enforce_head_department_membership: persist role ends before department ends.
        // EF otherwise batches department updates ahead of role updates in one SaveChanges.
        var roles = await database.Set<EmployeeRoleAssignment>()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var role in roles)
        {
            role.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(effectiveAt, role.StartedAt);
            role.Reason = reason;
        }

        if (roles.Count > 0)
        {
            await database.SaveChangesAsync(cancellationToken);
        }

        await EndActiveDepartmentsAsync(employeeId, effectiveAt, cancellationToken);

        if (!endCommittee)
        {
            return;
        }

        var memberships = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
            .Where(membership =>
                membership.EmployeeId == employeeId
                && membership.EndedAt == null
                && membership.OrganizationalGroupId
                    == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId)
            .Select(membership => membership.Id)
            .ToListAsync(cancellationToken);
        foreach (var membershipId in memberships)
        {
            var result = await committeeMemberships.RevokeAsync(
                new OrganizationalGroupMembershipRevokeCommand(
                    actorEmployeeId,
                    employeeId,
                    membershipId,
                    reason,
                    effectiveAt),
                cancellationToken);
            if (result is OrganizationalGroupMembershipMutationResult.ValidationFailed failed)
            {
                throw new InvalidOperationException(failed.Detail);
            }
        }
    }

    private async Task<bool> EndActiveHeadAssignmentsAsync(
        Guid employeeId,
        DateTimeOffset effectiveAt,
        CancellationToken cancellationToken)
    {
        var headAssignments = await (
            from assignment in database.Set<EmployeeRoleAssignment>()
            join role in database.Set<Role>() on assignment.RoleId equals role.Id
            where assignment.EmployeeId == employeeId
                  && assignment.EndedAt == null
                  && role.Code == RoleCodes.HeadOfDepartment
            select assignment).ToListAsync(cancellationToken);
        foreach (var assignment in headAssignments)
        {
            assignment.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(effectiveAt, assignment.StartedAt);
        }

        return headAssignments.Count > 0;
    }

    private async Task EndActiveJobsAsync(
        Guid employeeId,
        DateTimeOffset effectiveAt,
        CancellationToken cancellationToken)
    {
        var jobs = await database.Set<EmployeeJobAssignment>()
            .Where(job => job.EmployeeId == employeeId && job.EndedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var job in jobs)
        {
            job.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(effectiveAt, job.StartedAt);
        }
    }

    private async Task EndActiveDepartmentsAsync(
        Guid employeeId,
        DateTimeOffset effectiveAt,
        CancellationToken cancellationToken)
    {
        var memberships = await database.Set<EmployeeDepartmentMembership>()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var membership in memberships)
        {
            membership.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(effectiveAt, membership.StartedAt);
        }
    }

    private async Task EndActiveNonCeoRolesAsync(
        Guid employeeId,
        Guid ceoRoleId,
        DateTimeOffset effectiveAt,
        CancellationToken cancellationToken)
    {
        var roles = await database.Set<EmployeeRoleAssignment>()
            .Where(assignment =>
                assignment.EmployeeId == employeeId
                && assignment.EndedAt == null
                && assignment.RoleId != ceoRoleId)
            .ToListAsync(cancellationToken);
        foreach (var role in roles)
        {
            role.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(effectiveAt, role.StartedAt);
        }
    }

    private async Task<bool> IsActiveCeoEmployeeAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var employee = await database.Set<Employee>().AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == employeeId, cancellationToken);
        if (employee is null || employee.EmploymentStatus != EmploymentStatus.Active)
        {
            return false;
        }

        return await (
            from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
            join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
            where assignment.EmployeeId == employeeId
                  && assignment.EndedAt == null
                  && assignment.ScopeDepartmentId == null
                  && role.Code == RoleCodes.CEO
            select assignment.Id).AnyAsync(cancellationToken);
    }

    private async Task<bool> HasAdministrationOrCeoRoleAsync(Guid employeeId, CancellationToken cancellationToken) =>
        await (
            from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
            join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
            where assignment.EmployeeId == employeeId
                  && assignment.EndedAt == null
                  && (role.Code == RoleCodes.Administration
                      || role.Code == RoleCodes.CEO)
            select assignment.Id).AnyAsync(cancellationToken);

    private async Task<bool> RequiresDepartmentAsync(Guid employeeId, CancellationToken cancellationToken) =>
        await (
            from assignment in database.Set<EmployeeRoleAssignment>().AsNoTracking()
            join role in database.Set<Role>().AsNoTracking() on assignment.RoleId equals role.Id
            where assignment.EmployeeId == employeeId
                  && assignment.EndedAt == null
                  && (role.Code == RoleCodes.Employee
                      || role.Code == RoleCodes.HeadOfDepartment)
            select assignment.Id).AnyAsync(cancellationToken);

    private async Task<Dictionary<string, Guid>> LoadRoleCatalogAsync(CancellationToken cancellationToken) =>
        await database.Set<Role>().AsNoTracking()
            .ToDictionaryAsync(role => role.Code, role => role.Id, StringComparer.Ordinal, cancellationToken);

    private static bool TryResolveRoleIds(
        IReadOnlyList<EmploymentPortalRoleAssignmentInput> roles,
        IReadOnlyDictionary<string, Guid> catalog,
        out List<(Guid RoleId, Guid? Scope)> resolved,
        out string error)
    {
        resolved = [];
        error = string.Empty;
        foreach (var role in roles)
        {
            if (!catalog.TryGetValue(role.RoleCode, out var roleId))
            {
                error = $"Unknown role code '{role.RoleCode}'.";
                return false;
            }

            resolved.Add((roleId, role.ScopeDepartmentId));
        }

        return true;
    }

    private static bool IsUniqueViolation(DbUpdateException exception, string constraintName)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres
                && postgres.SqlState == PostgresErrorCodes.UniqueViolation
                && string.Equals(postgres.ConstraintName, constraintName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
