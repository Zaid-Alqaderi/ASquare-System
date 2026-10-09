using System.Security.Cryptography;
using System.Text;
using A.Square.InternalSystem.Employment.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Profiles.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Persistence;

public static class BootstrapEnvironmentGuard
{
    public static bool IsProduction(IHostEnvironment environment) =>
        environment.IsProduction();

    public static bool IsDevelopment(IHostEnvironment environment) =>
        environment.IsDevelopment();

    public static CompanyBootstrapResult? RefuseUnlessDevelopment(IHostEnvironment environment, string operation)
    {
        if (IsProduction(environment) || !IsDevelopment(environment))
        {
            return CompanyBootstrapResult.Refused(
                $"{operation} refuses Production and non-Development environments.");
        }

        return null;
    }

    public static bool IsForbiddenDatabaseName(string databaseName) =>
        databaseName.StartsWith("a_square_test_", StringComparison.OrdinalIgnoreCase) ||
        databaseName.Equals("a_square_internal_functional_tests", StringComparison.OrdinalIgnoreCase) ||
        databaseName.Equals("a_square_internal_test_admin", StringComparison.OrdinalIgnoreCase);

    public static long WorkforceAdvisoryLockKey { get; } = DeriveLockKey(CompanyBootstrapConstants.WorkforceAdvisoryLockName);

    private static long DeriveLockKey(string name)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(name));
        return BitConverter.ToInt64(hash, 0);
    }
}

public sealed class DatabaseCompanyWorkforceBootstrapService(
    InternalSystemDbContext database,
    IEmployeeProfileProvisioningService profileProvisioning,
    IHostEnvironment hostEnvironment)
    : ICompanyWorkforceBootstrapService
{
    public async Task<CompanyBootstrapResult> ExecuteAsync(
        CompanyManifest manifest,
        CompanyBootstrapMode mode,
        CancellationToken cancellationToken = default)
    {
        var structural = CompanyManifestParser.ValidateStructure(manifest);
        if (structural.Count > 0)
        {
            return CompanyBootstrapResult.Validation(structural);
        }

        var catalogIssues = await ValidateCatalogReferencesAsync(manifest, cancellationToken);
        if (catalogIssues.Count > 0)
        {
            return CompanyBootstrapResult.Validation(catalogIssues);
        }

        if (mode == CompanyBootstrapMode.ValidateOnly)
        {
            return CompanyBootstrapResult.Success("validate-only completed with zero writes.", 0, 0);
        }

        if (BootstrapEnvironmentGuard.RefuseUnlessDevelopment(hostEnvironment, "Company workforce bootstrap") is { } envRefuse)
        {
            return envRefuse;
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (!await TryAcquireWorkforceLockAsync(cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                database.ChangeTracker.Clear();
                return CompanyBootstrapResult.LockBusy();
            }

            var revalidation = await ValidateCatalogReferencesAsync(manifest, cancellationToken);
            if (revalidation.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                database.ChangeTracker.Clear();
                return CompanyBootstrapResult.Validation(revalidation);
            }

            var (created, matched, drift) = await ApplyOrMatchAsync(manifest, cancellationToken);
            if (drift.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                database.ChangeTracker.Clear();
                return CompanyBootstrapResult.Drift(drift);
            }

            if (mode == CompanyBootstrapMode.DryRun)
            {
                await transaction.RollbackAsync(cancellationToken);
                database.ChangeTracker.Clear();
                return CompanyBootstrapResult.Success(
                    "dry-run completed; workforce transaction rolled back.",
                    created,
                    matched);
            }

            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return CompanyBootstrapResult.Success("company workforce apply completed.", created, matched);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            database.ChangeTracker.Clear();
            return CompanyBootstrapResult.Unexpected(ex.Message);
        }
    }

    private async Task<bool> TryAcquireWorkforceLockAsync(CancellationToken cancellationToken)
    {
        var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = database.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = "SELECT pg_try_advisory_xact_lock(@key)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "key";
        parameter.Value = BootstrapEnvironmentGuard.WorkforceAdvisoryLockKey;
        command.Parameters.Add(parameter);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is true;
    }

    private async Task<IReadOnlyList<CompanyBootstrapIssue>> ValidateCatalogReferencesAsync(
        CompanyManifest manifest,
        CancellationToken cancellationToken)
    {
        var issues = new List<CompanyBootstrapIssue>();
        var departments = await database.Departments.AsNoTracking()
            .ToDictionaryAsync(department => department.NormalizedCode, cancellationToken);
        var roles = await database.Roles.AsNoTracking()
            .ToDictionaryAsync(role => role.NormalizedCode, cancellationToken);
        var groups = await database.OrganizationalGroups.AsNoTracking()
            .ToDictionaryAsync(group => group.NormalizedCode, cancellationToken);

        for (var index = 0; index < manifest.Employees.Count; index++)
        {
            var path = $"employees[{index}]";
            var employee = manifest.Employees[index];
            if (employee.DepartmentMembership is not null)
            {
                var code = employee.DepartmentMembership.DepartmentCode.ToUpperInvariant();
                if (!departments.ContainsKey(code))
                {
                    issues.Add(new($"{path}.departmentMembership.departmentCode", $"Unknown department code '{employee.DepartmentMembership.DepartmentCode}'."));
                }
            }

            foreach (var role in employee.RoleAssignments)
            {
                if (!roles.ContainsKey(role.RoleCode.ToUpperInvariant()))
                {
                    issues.Add(new($"{path}.roleAssignments", $"Unknown role code '{role.RoleCode}'."));
                }

                if (role.ScopeDepartmentCode is not null &&
                    !departments.ContainsKey(role.ScopeDepartmentCode.ToUpperInvariant()))
                {
                    issues.Add(new($"{path}.roleAssignments", $"Unknown scope department '{role.ScopeDepartmentCode}'."));
                }
            }

            foreach (var group in employee.OrganizationalGroupMemberships)
            {
                if (!groups.ContainsKey(group.GroupCode.ToUpperInvariant()))
                {
                    issues.Add(new($"{path}.organizationalGroupMemberships", $"Unknown group code '{group.GroupCode}'."));
                }
            }
        }

        return issues;
    }

    private async Task<(int Created, int Matched, List<CompanyBootstrapIssue> Drift)> ApplyOrMatchAsync(
        CompanyManifest manifest,
        CancellationToken cancellationToken)
    {
        var drift = new List<CompanyBootstrapIssue>();
        var created = 0;
        var matched = 0;
        var departments = await database.Departments.AsNoTracking()
            .ToDictionaryAsync(department => department.NormalizedCode, cancellationToken);
        var roles = await database.Roles.AsNoTracking()
            .ToDictionaryAsync(role => role.NormalizedCode, cancellationToken);
        var groups = await database.OrganizationalGroups.AsNoTracking()
            .ToDictionaryAsync(group => group.NormalizedCode, cancellationToken);

        var ceoId = manifest.Employees.Single(employee => employee.IsBootstrapCeo).EmployeeId;
        var ordered = manifest.Employees
            .OrderByDescending(employee => employee.IsBootstrapCeo)
            .ThenBy(employee => employee.EmployeeNumber, StringComparer.Ordinal)
            .ToArray();

        // Usernames assigned to other employees created earlier in this same batch — a plain DB uniqueness check
        // alone would miss them, since newly Added-but-unsaved entities aren't visible to a fresh query.
        var assignedUsernames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var employee in ordered)
        {
            var existing = await database.Employees
                .SingleOrDefaultAsync(candidate => candidate.Id == employee.EmployeeId, cancellationToken);
            if (existing is null)
            {
                var conflict = await FindNaturalKeyConflictAsync(employee, cancellationToken);
                if (conflict is not null)
                {
                    drift.Add(conflict);
                    continue;
                }

                await CreateEmployeeGraphAsync(employee, ceoId, departments, roles, groups, assignedUsernames, cancellationToken);
                created++;
                continue;
            }

            var matchIssues = await MatchExistingAsync(employee, existing, ceoId, departments, roles, groups, cancellationToken);
            if (matchIssues.Count > 0)
            {
                drift.AddRange(matchIssues);
            }
            else
            {
                matched++;
            }
        }

        return (created, matched, drift);
    }

    private async Task<CompanyBootstrapIssue?> FindNaturalKeyConflictAsync(
        CompanyManifestEmployee employee,
        CancellationToken cancellationToken)
    {
        var byNumber = await database.Employees.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.EmployeeNumber == employee.EmployeeNumber, cancellationToken);
        if (byNumber is not null)
        {
            return new CompanyBootstrapIssue(
                $"employees[{employee.EmployeeId}].employeeNumber",
                "employee_number already exists under a different employee id.");
        }

        var byEmail = await database.Employees.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.NormalizedWorkEmail == employee.NormalizedWorkEmail, cancellationToken);
        if (byEmail is not null)
        {
            return new CompanyBootstrapIssue(
                $"employees[{employee.EmployeeId}].workEmail",
                "normalized_work_email already exists under a different employee id.");
        }

        return null;
    }

    private async Task CreateEmployeeGraphAsync(
        CompanyManifestEmployee employee,
        Guid ceoEmployeeId,
        IReadOnlyDictionary<string, Department> departments,
        IReadOnlyDictionary<string, Role> roles,
        IReadOnlyDictionary<string, OrganizationalGroup> groups,
        HashSet<string> assignedUsernames,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var actorId = employee.IsBootstrapCeo ? employee.EmployeeId : ceoEmployeeId;
        var createdBy = employee.IsBootstrapCeo ? (Guid?)null : ceoEmployeeId;
        if (!Enum.TryParse<EmploymentStatus>(employee.EmploymentStatus, ignoreCase: false, out var status))
        {
            throw new InvalidOperationException($"Invalid employment status '{employee.EmploymentStatus}'.");
        }

        async Task<bool> IsUsernameTakenAsync(string candidate) =>
            assignedUsernames.Contains(candidate) || await database.Employees.AsNoTracking()
                .AnyAsync(candidateEmployee => candidateEmployee.Username == candidate, cancellationToken);

        var username = await EmployeeUsernamePolicy.ResolveUniqueAsync(employee.DisplayName, IsUsernameTakenAsync);
        assignedUsernames.Add(username);

        database.Employees.Add(new Employee
        {
            Id = employee.EmployeeId,
            EmployeeNumber = employee.EmployeeNumber,
            DisplayName = employee.DisplayName,
            Username = username,
            WorkEmail = employee.WorkEmail,
            NormalizedWorkEmail = employee.NormalizedWorkEmail,
            Gender = Gender.Male,
            EmploymentStatus = status,
            HiredAt = employee.HiredAt,
            ActivatedAt = employee.ActivatedAt,
            DeactivatedAt = null,
            CreatedByEmployeeId = createdBy,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        });

        if (employee.IsBootstrapCeo)
        {
            await database.SaveChangesAsync(cancellationToken);
        }

        database.EmployeeJobAssignments.Add(new EmployeeJobAssignment
        {
            Id = employee.JobAssignment.Id,
            EmployeeId = employee.EmployeeId,
            JobTitle = employee.JobAssignment.JobTitle,
            StartedAt = employee.JobAssignment.StartedAt,
            EndedAt = null,
            ChangeReason = "Company bootstrap",
            AssignedByEmployeeId = actorId,
            CreatedAt = now,
        });

        if (employee.DepartmentMembership is not null)
        {
            var department = departments[employee.DepartmentMembership.DepartmentCode.ToUpperInvariant()];
            database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = employee.DepartmentMembership.Id,
                EmployeeId = employee.EmployeeId,
                DepartmentId = department.Id,
                StartedAt = employee.DepartmentMembership.StartedAt,
                EndedAt = null,
                AssignedByEmployeeId = actorId,
                ChangeReason = "Company bootstrap",
                CreatedAt = now,
            });
        }

        foreach (var roleAssignment in employee.RoleAssignments)
        {
            var role = roles[roleAssignment.RoleCode.ToUpperInvariant()];
            Guid? scopeDepartmentId = null;
            if (roleAssignment.ScopeDepartmentCode is not null)
            {
                scopeDepartmentId = departments[roleAssignment.ScopeDepartmentCode.ToUpperInvariant()].Id;
            }

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = roleAssignment.Id,
                EmployeeId = employee.EmployeeId,
                RoleId = role.Id,
                ScopeDepartmentId = scopeDepartmentId,
                StartedAt = roleAssignment.StartedAt,
                EndedAt = null,
                AssignedByEmployeeId = actorId,
                Reason = "Company bootstrap",
                CreatedAt = now,
            });
        }

        foreach (var groupMembership in employee.OrganizationalGroupMemberships)
        {
            var group = groups[groupMembership.GroupCode.ToUpperInvariant()];
            database.OrganizationalGroupMemberships.Add(new OrganizationalGroupMembership
            {
                Id = groupMembership.Id,
                OrganizationalGroupId = group.Id,
                EmployeeId = employee.EmployeeId,
                StartedAt = groupMembership.StartedAt,
                EndedAt = null,
                AssignedByEmployeeId = actorId,
                Reason = "Company bootstrap",
                CreatedAt = now,
            });
        }

        if (!Enum.TryParse<EmploymentStatus>(employee.StatusHistory.PreviousStatus, out var previousStatus) ||
            !Enum.TryParse<EmploymentStatus>(employee.StatusHistory.NewStatus, out var newStatus))
        {
            throw new InvalidOperationException("Invalid status history values.");
        }

        database.EmployeeStatusHistory.Add(new EmployeeStatusHistory(
            employee.StatusHistory.Id,
            employee.EmployeeId,
            previousStatus,
            newStatus,
            employee.StatusHistory.Reason,
            actorId,
            employee.StatusHistory.ChangedAt,
            employee.StatusHistory.Id));

        var roleCodes = employee.RoleAssignments.Select(role => role.RoleCode).ToArray();
        Guid? departmentId = employee.DepartmentMembership is null
            ? null
            : departments[employee.DepartmentMembership.DepartmentCode.ToUpperInvariant()].Id;
        var groupIds = employee.OrganizationalGroupMemberships
            .Select(membership => groups[membership.GroupCode.ToUpperInvariant()].Id)
            .ToArray();

        database.EmploymentChangeSets.Add(new EmploymentChangeSet(
            employee.ChangeSet.Id,
            employee.EmployeeId,
            employee.ChangeSet.OperationType,
            actorId,
            employee.ChangeSet.Reason ?? "Company bootstrap",
            new EmploymentAuditSnapshot(),
            new EmploymentAuditSnapshot(
                EmployeeNumber: employee.EmployeeNumber,
                DisplayName: employee.DisplayName,
                WorkEmail: employee.WorkEmail,
                EmploymentStatus: employee.EmploymentStatus,
                HiredAt: employee.HiredAt,
                ActivatedAt: employee.ActivatedAt,
                JobTitle: employee.JobAssignment.JobTitle,
                DepartmentId: departmentId,
                RoleCodes: roleCodes,
                OrganizationalGroupIds: groupIds),
            employee.ChangeSet.Id,
            employee.ChangeSet.PerformedAt));

        await profileProvisioning.ProvisionEmptyProfileAsync(employee.EmployeeId, cancellationToken);
    }

    private async Task<List<CompanyBootstrapIssue>> MatchExistingAsync(
        CompanyManifestEmployee employee,
        Employee existing,
        Guid bootstrapCeoId,
        IReadOnlyDictionary<string, Department> departments,
        IReadOnlyDictionary<string, Role> roles,
        IReadOnlyDictionary<string, OrganizationalGroup> groups,
        CancellationToken cancellationToken)
    {
        var issues = new List<CompanyBootstrapIssue>();
        var path = $"employees[{employee.EmployeeId}]";
        if (!string.Equals(existing.EmployeeNumber, employee.EmployeeNumber, StringComparison.Ordinal))
        {
            issues.Add(new($"{path}.employeeNumber", "Drift in employee_number."));
        }

        if (!string.Equals(existing.DisplayName, employee.DisplayName, StringComparison.Ordinal))
        {
            issues.Add(new($"{path}.displayName", "Drift in display_name."));
        }

        if (!string.Equals(existing.NormalizedWorkEmail, employee.NormalizedWorkEmail, StringComparison.Ordinal))
        {
            issues.Add(new($"{path}.workEmail", "Drift in normalized_work_email."));
        }

        if (!string.Equals(existing.EmploymentStatus.ToString(), employee.EmploymentStatus, StringComparison.Ordinal))
        {
            issues.Add(new($"{path}.employmentStatus", "Drift in employment_status."));
        }

        if (!SameInstant(existing.HiredAt, employee.HiredAt))
        {
            issues.Add(new($"{path}.hiredAt", "Drift in hired_at."));
        }

        if (!NullableSameInstant(existing.ActivatedAt, employee.ActivatedAt))
        {
            issues.Add(new($"{path}.activatedAt", "Drift in activated_at."));
        }

        if (employee.IsBootstrapCeo)
        {
            if (existing.CreatedByEmployeeId is not null)
            {
                issues.Add(new($"{path}.createdByEmployeeId", "Bootstrap CEO must retain null created_by_employee_id."));
            }
        }
        else if (existing.CreatedByEmployeeId != bootstrapCeoId)
        {
            issues.Add(new($"{path}.createdByEmployeeId", "Drift in created_by_employee_id."));
        }

        var job = await database.EmployeeJobAssignments.AsNoTracking()
            .SingleOrDefaultAsync(assignment => assignment.Id == employee.JobAssignment.Id, cancellationToken);
        if (job is null ||
            job.EmployeeId != employee.EmployeeId ||
            !string.Equals(job.JobTitle, employee.JobAssignment.JobTitle, StringComparison.Ordinal) ||
            !SameInstant(job.StartedAt, employee.JobAssignment.StartedAt) ||
            job.EndedAt is not null)
        {
            issues.Add(new($"{path}.jobAssignment", "Drift in job assignment."));
        }

        if (employee.DepartmentMembership is null)
        {
            var unexpected = await database.EmployeeDepartmentMemberships.AsNoTracking()
                .AnyAsync(membership => membership.EmployeeId == employee.EmployeeId && membership.EndedAt == null, cancellationToken);
            if (unexpected)
            {
                issues.Add(new($"{path}.departmentMembership", "Unexpected active department membership."));
            }
        }
        else
        {
            var expectedDepartmentId = departments[employee.DepartmentMembership.DepartmentCode.ToUpperInvariant()].Id;
            var membership = await database.EmployeeDepartmentMemberships.AsNoTracking()
                .SingleOrDefaultAsync(candidate => candidate.Id == employee.DepartmentMembership.Id, cancellationToken);
            if (membership is null ||
                membership.EmployeeId != employee.EmployeeId ||
                membership.DepartmentId != expectedDepartmentId ||
                !SameInstant(membership.StartedAt, employee.DepartmentMembership.StartedAt) ||
                membership.EndedAt is not null)
            {
                issues.Add(new($"{path}.departmentMembership", "Drift in department membership."));
            }
        }

        foreach (var roleAssignment in employee.RoleAssignments)
        {
            var expectedRoleId = roles[roleAssignment.RoleCode.ToUpperInvariant()].Id;
            Guid? expectedScope = roleAssignment.ScopeDepartmentCode is null
                ? null
                : departments[roleAssignment.ScopeDepartmentCode.ToUpperInvariant()].Id;
            var stored = await database.EmployeeRoleAssignments.AsNoTracking()
                .SingleOrDefaultAsync(candidate => candidate.Id == roleAssignment.Id, cancellationToken);
            if (stored is null ||
                stored.EmployeeId != employee.EmployeeId ||
                stored.RoleId != expectedRoleId ||
                stored.ScopeDepartmentId != expectedScope ||
                !SameInstant(stored.StartedAt, roleAssignment.StartedAt) ||
                stored.EndedAt is not null)
            {
                issues.Add(new($"{path}.roleAssignments", $"Drift in role assignment '{roleAssignment.Id}'."));
            }
        }

        foreach (var groupMembership in employee.OrganizationalGroupMemberships)
        {
            var expectedGroupId = groups[groupMembership.GroupCode.ToUpperInvariant()].Id;
            var stored = await database.OrganizationalGroupMemberships.AsNoTracking()
                .SingleOrDefaultAsync(candidate => candidate.Id == groupMembership.Id, cancellationToken);
            if (stored is null ||
                stored.EmployeeId != employee.EmployeeId ||
                stored.OrganizationalGroupId != expectedGroupId ||
                !SameInstant(stored.StartedAt, groupMembership.StartedAt) ||
                stored.EndedAt is not null)
            {
                issues.Add(new($"{path}.organizationalGroupMemberships", $"Drift in group membership '{groupMembership.Id}'."));
            }
        }

        var history = await database.EmployeeStatusHistory.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == employee.StatusHistory.Id, cancellationToken);
        if (history is null ||
            history.EmployeeId != employee.EmployeeId ||
            !string.Equals(history.PreviousStatus.ToString(), employee.StatusHistory.PreviousStatus, StringComparison.Ordinal) ||
            !string.Equals(history.NewStatus.ToString(), employee.StatusHistory.NewStatus, StringComparison.Ordinal) ||
            !SameInstant(history.ChangedAt, employee.StatusHistory.ChangedAt))
        {
            issues.Add(new($"{path}.statusHistory", "Drift in status history."));
        }

        var changeSet = await database.EmploymentChangeSets.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == employee.ChangeSet.Id, cancellationToken);
        if (changeSet is null ||
            changeSet.TargetEmployeeId != employee.EmployeeId ||
            !string.Equals(changeSet.OperationType, employee.ChangeSet.OperationType, StringComparison.Ordinal) ||
            !SameInstant(changeSet.PerformedAt, employee.ChangeSet.PerformedAt))
        {
            issues.Add(new($"{path}.changeSet", "Drift in employment change set."));
        }

        var profileExists = await database.EmployeeProfiles.AsNoTracking()
            .AnyAsync(profile => profile.EmployeeId == employee.EmployeeId, cancellationToken);
        if (!profileExists)
        {
            issues.Add(new($"{path}.profile", "Expected empty employee_profiles row is missing."));
        }

        return issues;
    }

    private static bool SameInstant(DateTimeOffset left, DateTimeOffset right) =>
        left.UtcTicks == right.UtcTicks;

    private static bool NullableSameInstant(DateTimeOffset? left, DateTimeOffset? right) =>
        left is null && right is null ||
        left is not null && right is not null && left.Value.UtcTicks == right.Value.UtcTicks;
}
