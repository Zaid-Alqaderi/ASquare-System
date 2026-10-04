using System.Text.Json;
using System.Text.Json.Serialization;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Employment.Application;

public sealed class CompanyManifest
{
    public int SchemaVersion { get; init; }
    public string CompanyCode { get; init; } = string.Empty;
    public IReadOnlyList<CompanyManifestEmployee> Employees { get; init; } = [];
    public IReadOnlyList<CompanyManifestIdentityLink> IdentityLinks { get; init; } = [];
}

public sealed class CompanyManifestEmployee
{
    public Guid EmployeeId { get; init; }
    public string EmployeeNumber { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string WorkEmail { get; init; } = string.Empty;
    public string NormalizedWorkEmail { get; init; } = string.Empty;
    public string EmploymentStatus { get; init; } = string.Empty;
    public DateTimeOffset HiredAt { get; init; }
    public DateTimeOffset? ActivatedAt { get; init; }
    public bool IsBootstrapCeo { get; init; }
    public CompanyManifestJobAssignment JobAssignment { get; init; } = null!;
    public CompanyManifestDepartmentMembership? DepartmentMembership { get; init; }
    public IReadOnlyList<CompanyManifestRoleAssignment> RoleAssignments { get; init; } = [];
    public IReadOnlyList<CompanyManifestOrganizationalGroupMembership> OrganizationalGroupMemberships { get; init; } = [];
    public CompanyManifestStatusHistory StatusHistory { get; init; } = null!;
    public CompanyManifestChangeSet ChangeSet { get; init; } = null!;
}

public sealed class CompanyManifestJobAssignment
{
    public Guid Id { get; init; }
    public string JobTitle { get; init; } = string.Empty;
    public DateTimeOffset StartedAt { get; init; }
}

public sealed class CompanyManifestDepartmentMembership
{
    public Guid Id { get; init; }
    public string DepartmentCode { get; init; } = string.Empty;
    public DateTimeOffset StartedAt { get; init; }
}

public sealed class CompanyManifestRoleAssignment
{
    public Guid Id { get; init; }
    public string RoleCode { get; init; } = string.Empty;
    public string? ScopeDepartmentCode { get; init; }
    public DateTimeOffset StartedAt { get; init; }
}

public sealed class CompanyManifestOrganizationalGroupMembership
{
    public Guid Id { get; init; }
    public string GroupCode { get; init; } = string.Empty;
    public DateTimeOffset StartedAt { get; init; }
}

public sealed class CompanyManifestStatusHistory
{
    public Guid Id { get; init; }
    public string PreviousStatus { get; init; } = string.Empty;
    public string NewStatus { get; init; } = string.Empty;
    public DateTimeOffset ChangedAt { get; init; }
    public string? Reason { get; init; }
}

public sealed class CompanyManifestChangeSet
{
    public Guid Id { get; init; }
    public string OperationType { get; init; } = string.Empty;
    public DateTimeOffset PerformedAt { get; init; }
    public string? Reason { get; init; }
}

public sealed class CompanyManifestIdentityLink
{
    public Guid EmployeeId { get; init; }
    public string Provider { get; init; } = string.Empty;
    public string? TenantId { get; init; }
    public string SubjectId { get; init; } = string.Empty;
}

public static class CompanyManifestParser
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static CompanyManifest Parse(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var document = JsonSerializer.Deserialize<CompanyManifestDocument>(json, SerializerOptions)
            ?? throw new InvalidOperationException("Manifest JSON deserialized to null.");
        return Normalize(document);
    }

    public static (CompanyManifest? Manifest, IReadOnlyList<CompanyBootstrapIssue> Issues) TryParseAndValidateStructure(string json)
    {
        try
        {
            var manifest = Parse(json);
            var issues = ValidateStructure(manifest);
            return issues.Count == 0 ? (manifest, []) : (null, issues);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        {
            return (null, [new CompanyBootstrapIssue("manifest", ex.Message)]);
        }
    }

    public static IReadOnlyList<CompanyBootstrapIssue> ValidateStructure(CompanyManifest manifest)
    {
        var issues = new List<CompanyBootstrapIssue>();
        if (manifest.SchemaVersion != CompanyBootstrapConstants.ManifestSchemaVersion)
        {
            issues.Add(new("schemaVersion", $"schemaVersion must be {CompanyBootstrapConstants.ManifestSchemaVersion}."));
        }

        if (string.IsNullOrWhiteSpace(manifest.CompanyCode))
        {
            issues.Add(new("companyCode", "companyCode is required."));
        }

        if (manifest.Employees.Count == 0)
        {
            issues.Add(new("employees", "At least one employee is required."));
        }

        var ceoCount = manifest.Employees.Count(employee => employee.IsBootstrapCeo);
        if (ceoCount != 1)
        {
            issues.Add(new("employees", "Exactly one employee must have isBootstrapCeo=true."));
        }

        var employeeIds = new HashSet<Guid>();
        var numbers = new HashSet<string>(StringComparer.Ordinal);
        var emails = new HashSet<string>(StringComparer.Ordinal);
        var allIds = new HashSet<Guid>();

        for (var index = 0; index < manifest.Employees.Count; index++)
        {
            var path = $"employees[{index}]";
            var employee = manifest.Employees[index];
            if (employee.EmployeeId == Guid.Empty)
            {
                issues.Add(new($"{path}.employeeId", "employeeId is required."));
            }
            else if (!employeeIds.Add(employee.EmployeeId) || !allIds.Add(employee.EmployeeId))
            {
                issues.Add(new($"{path}.employeeId", "Duplicate employeeId."));
            }

            if (string.IsNullOrWhiteSpace(employee.EmployeeNumber) || !numbers.Add(employee.EmployeeNumber))
            {
                issues.Add(new($"{path}.employeeNumber", "employeeNumber must be unique and non-empty."));
            }

            if (string.IsNullOrWhiteSpace(employee.DisplayName))
            {
                issues.Add(new($"{path}.displayName", "displayName is required."));
            }

            if (string.IsNullOrWhiteSpace(employee.NormalizedWorkEmail) || !emails.Add(employee.NormalizedWorkEmail))
            {
                issues.Add(new($"{path}.workEmail", "workEmail must be unique and non-empty."));
            }

            if (!IsValidStatus(employee.EmploymentStatus))
            {
                issues.Add(new($"{path}.employmentStatus", "employmentStatus is invalid."));
            }

            ValidateJob(path, employee.JobAssignment, allIds, issues);
            if (employee.DepartmentMembership is not null)
            {
                ValidateDepartment(path, employee.DepartmentMembership, allIds, issues);
            }

            for (var roleIndex = 0; roleIndex < employee.RoleAssignments.Count; roleIndex++)
            {
                ValidateRole($"{path}.roleAssignments[{roleIndex}]", employee.RoleAssignments[roleIndex], allIds, issues);
            }

            for (var groupIndex = 0; groupIndex < employee.OrganizationalGroupMemberships.Count; groupIndex++)
            {
                ValidateGroup($"{path}.organizationalGroupMemberships[{groupIndex}]", employee.OrganizationalGroupMemberships[groupIndex], allIds, issues);
            }

            ValidateStatusHistory($"{path}.statusHistory", employee.StatusHistory, allIds, issues);
            ValidateChangeSet($"{path}.changeSet", employee.ChangeSet, allIds, issues);
        }

        for (var index = 0; index < manifest.IdentityLinks.Count; index++)
        {
            var path = $"identityLinks[{index}]";
            var link = manifest.IdentityLinks[index];
            if (!employeeIds.Contains(link.EmployeeId))
            {
                issues.Add(new($"{path}.employeeId", "identityLinks.employeeId must reference a manifest employee."));
            }

            if (string.IsNullOrWhiteSpace(link.Provider) || string.IsNullOrWhiteSpace(link.SubjectId))
            {
                issues.Add(new(path, "provider and subjectId are required."));
            }
        }

        return issues;
    }

    private static CompanyManifest Normalize(CompanyManifestDocument document)
    {
        var employees = (document.Employees ?? []).Select(employee =>
        {
            var email = (employee.WorkEmail ?? string.Empty).Trim();
            return new CompanyManifestEmployee
            {
                EmployeeId = employee.EmployeeId,
                EmployeeNumber = (employee.EmployeeNumber ?? string.Empty).Trim(),
                DisplayName = (employee.DisplayName ?? string.Empty).Trim(),
                WorkEmail = email,
                NormalizedWorkEmail = email.ToUpperInvariant(),
                EmploymentStatus = (employee.EmploymentStatus ?? string.Empty).Trim(),
                HiredAt = employee.HiredAt,
                ActivatedAt = employee.ActivatedAt,
                IsBootstrapCeo = employee.IsBootstrapCeo,
                JobAssignment = new CompanyManifestJobAssignment
                {
                    Id = employee.JobAssignment?.Id ?? Guid.Empty,
                    JobTitle = (employee.JobAssignment?.JobTitle ?? string.Empty).Trim(),
                    StartedAt = employee.JobAssignment?.StartedAt ?? default,
                },
                DepartmentMembership = employee.DepartmentMembership is null
                    ? null
                    : new CompanyManifestDepartmentMembership
                    {
                        Id = employee.DepartmentMembership.Id,
                        DepartmentCode = (employee.DepartmentMembership.DepartmentCode ?? string.Empty).Trim(),
                        StartedAt = employee.DepartmentMembership.StartedAt,
                    },
                RoleAssignments = (employee.RoleAssignments ?? []).Select(role => new CompanyManifestRoleAssignment
                {
                    Id = role.Id,
                    RoleCode = (role.RoleCode ?? string.Empty).Trim(),
                    ScopeDepartmentCode = string.IsNullOrWhiteSpace(role.ScopeDepartmentCode)
                        ? null
                        : role.ScopeDepartmentCode.Trim(),
                    StartedAt = role.StartedAt,
                }).ToArray(),
                OrganizationalGroupMemberships = (employee.OrganizationalGroupMemberships ?? []).Select(group =>
                    new CompanyManifestOrganizationalGroupMembership
                    {
                        Id = group.Id,
                        GroupCode = (group.GroupCode ?? string.Empty).Trim(),
                        StartedAt = group.StartedAt,
                    }).ToArray(),
                StatusHistory = new CompanyManifestStatusHistory
                {
                    Id = employee.StatusHistory?.Id ?? Guid.Empty,
                    PreviousStatus = (employee.StatusHistory?.PreviousStatus ?? string.Empty).Trim(),
                    NewStatus = (employee.StatusHistory?.NewStatus ?? string.Empty).Trim(),
                    ChangedAt = employee.StatusHistory?.ChangedAt ?? default,
                    Reason = string.IsNullOrWhiteSpace(employee.StatusHistory?.Reason)
                        ? null
                        : employee.StatusHistory!.Reason.Trim(),
                },
                ChangeSet = new CompanyManifestChangeSet
                {
                    Id = employee.ChangeSet?.Id ?? Guid.Empty,
                    OperationType = (employee.ChangeSet?.OperationType ?? string.Empty).Trim(),
                    PerformedAt = employee.ChangeSet?.PerformedAt ?? default,
                    Reason = string.IsNullOrWhiteSpace(employee.ChangeSet?.Reason)
                        ? null
                        : employee.ChangeSet!.Reason.Trim(),
                },
            };
        }).ToArray();

        var links = (document.IdentityLinks ?? []).Select(link => new CompanyManifestIdentityLink
        {
            EmployeeId = link.EmployeeId,
            Provider = (link.Provider ?? string.Empty).Trim(),
            TenantId = string.IsNullOrWhiteSpace(link.TenantId) ? null : link.TenantId.Trim(),
            SubjectId = (link.SubjectId ?? string.Empty).Trim(),
        }).ToArray();

        return new CompanyManifest
        {
            SchemaVersion = document.SchemaVersion,
            CompanyCode = (document.CompanyCode ?? string.Empty).Trim(),
            Employees = employees,
            IdentityLinks = links,
        };
    }

    private static void ValidateJob(
        string path,
        CompanyManifestJobAssignment job,
        HashSet<Guid> allIds,
        List<CompanyBootstrapIssue> issues)
    {
        if (job.Id == Guid.Empty || !allIds.Add(job.Id))
        {
            issues.Add(new($"{path}.jobAssignment.id", "jobAssignment.id must be a unique non-empty UUID."));
        }

        if (string.IsNullOrWhiteSpace(job.JobTitle))
        {
            issues.Add(new($"{path}.jobAssignment.jobTitle", "jobTitle is required."));
        }

        if (job.StartedAt == default)
        {
            issues.Add(new($"{path}.jobAssignment.startedAt", "startedAt is required."));
        }
    }

    private static void ValidateDepartment(
        string path,
        CompanyManifestDepartmentMembership membership,
        HashSet<Guid> allIds,
        List<CompanyBootstrapIssue> issues)
    {
        if (membership.Id == Guid.Empty || !allIds.Add(membership.Id))
        {
            issues.Add(new($"{path}.departmentMembership.id", "departmentMembership.id must be a unique non-empty UUID."));
        }

        if (string.IsNullOrWhiteSpace(membership.DepartmentCode))
        {
            issues.Add(new($"{path}.departmentMembership.departmentCode", "departmentCode is required."));
        }
    }

    private static void ValidateRole(
        string path,
        CompanyManifestRoleAssignment role,
        HashSet<Guid> allIds,
        List<CompanyBootstrapIssue> issues)
    {
        if (role.Id == Guid.Empty || !allIds.Add(role.Id))
        {
            issues.Add(new($"{path}.id", "role assignment id must be a unique non-empty UUID."));
        }

        if (string.IsNullOrWhiteSpace(role.RoleCode))
        {
            issues.Add(new($"{path}.roleCode", "roleCode is required."));
        }

        if (string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
            string.IsNullOrWhiteSpace(role.ScopeDepartmentCode))
        {
            issues.Add(new($"{path}.scopeDepartmentCode", "HeadOfDepartment requires scopeDepartmentCode."));
        }

        if (!string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(role.ScopeDepartmentCode))
        {
            issues.Add(new($"{path}.scopeDepartmentCode", "Only HeadOfDepartment may set scopeDepartmentCode."));
        }
    }

    private static void ValidateGroup(
        string path,
        CompanyManifestOrganizationalGroupMembership membership,
        HashSet<Guid> allIds,
        List<CompanyBootstrapIssue> issues)
    {
        if (membership.Id == Guid.Empty || !allIds.Add(membership.Id))
        {
            issues.Add(new($"{path}.id", "organizational group membership id must be a unique non-empty UUID."));
        }

        if (string.IsNullOrWhiteSpace(membership.GroupCode))
        {
            issues.Add(new($"{path}.groupCode", "groupCode is required."));
        }
    }

    private static void ValidateStatusHistory(
        string path,
        CompanyManifestStatusHistory history,
        HashSet<Guid> allIds,
        List<CompanyBootstrapIssue> issues)
    {
        if (history.Id == Guid.Empty || !allIds.Add(history.Id))
        {
            issues.Add(new($"{path}.id", "statusHistory.id must be a unique non-empty UUID."));
        }

        if (!IsValidStatus(history.PreviousStatus) || !IsValidStatus(history.NewStatus))
        {
            issues.Add(new(path, "previousStatus and newStatus must be valid employment statuses."));
        }
    }

    private static void ValidateChangeSet(
        string path,
        CompanyManifestChangeSet changeSet,
        HashSet<Guid> allIds,
        List<CompanyBootstrapIssue> issues)
    {
        if (changeSet.Id == Guid.Empty || !allIds.Add(changeSet.Id))
        {
            issues.Add(new($"{path}.id", "changeSet.id must be a unique non-empty UUID."));
        }

        if (changeSet.OperationType is not (
            CompanyBootstrapConstants.AllowedChangeSetHire or
            CompanyBootstrapConstants.AllowedChangeSetActivate))
        {
            issues.Add(new($"{path}.operationType",
                $"operationType must be '{CompanyBootstrapConstants.AllowedChangeSetHire}' or '{CompanyBootstrapConstants.AllowedChangeSetActivate}' for Company Bootstrap V1."));
        }
    }

    private static bool IsValidStatus(string status) =>
        status is "PendingOnboarding" or "Active" or "Deactivated";

    private sealed class CompanyManifestDocument
    {
        public int SchemaVersion { get; init; }
        public string? CompanyCode { get; init; }
        public List<CompanyManifestEmployeeDocument>? Employees { get; init; }
        public List<CompanyManifestIdentityLinkDocument>? IdentityLinks { get; init; }
    }

    private sealed class CompanyManifestEmployeeDocument
    {
        public Guid EmployeeId { get; init; }
        public string? EmployeeNumber { get; init; }
        public string? DisplayName { get; init; }
        public string? WorkEmail { get; init; }
        public string? EmploymentStatus { get; init; }
        public DateTimeOffset HiredAt { get; init; }
        public DateTimeOffset? ActivatedAt { get; init; }
        public bool IsBootstrapCeo { get; init; }
        public CompanyManifestJobAssignmentDocument? JobAssignment { get; init; }
        public CompanyManifestDepartmentMembershipDocument? DepartmentMembership { get; init; }
        public List<CompanyManifestRoleAssignmentDocument>? RoleAssignments { get; init; }
        public List<CompanyManifestOrganizationalGroupMembershipDocument>? OrganizationalGroupMemberships { get; init; }
        public CompanyManifestStatusHistoryDocument? StatusHistory { get; init; }
        public CompanyManifestChangeSetDocument? ChangeSet { get; init; }
    }

    private sealed class CompanyManifestJobAssignmentDocument
    {
        public Guid Id { get; init; }
        public string? JobTitle { get; init; }
        public DateTimeOffset StartedAt { get; init; }
    }

    private sealed class CompanyManifestDepartmentMembershipDocument
    {
        public Guid Id { get; init; }
        public string? DepartmentCode { get; init; }
        public DateTimeOffset StartedAt { get; init; }
    }

    private sealed class CompanyManifestRoleAssignmentDocument
    {
        public Guid Id { get; init; }
        public string? RoleCode { get; init; }
        public string? ScopeDepartmentCode { get; init; }
        public DateTimeOffset StartedAt { get; init; }
    }

    private sealed class CompanyManifestOrganizationalGroupMembershipDocument
    {
        public Guid Id { get; init; }
        public string? GroupCode { get; init; }
        public DateTimeOffset StartedAt { get; init; }
    }

    private sealed class CompanyManifestStatusHistoryDocument
    {
        public Guid Id { get; init; }
        public string? PreviousStatus { get; init; }
        public string? NewStatus { get; init; }
        public DateTimeOffset ChangedAt { get; init; }
        public string? Reason { get; init; }
    }

    private sealed class CompanyManifestChangeSetDocument
    {
        public Guid Id { get; init; }
        public string? OperationType { get; init; }
        public DateTimeOffset PerformedAt { get; init; }
        public string? Reason { get; init; }
    }

    private sealed class CompanyManifestIdentityLinkDocument
    {
        public Guid EmployeeId { get; init; }
        public string? Provider { get; init; }
        public string? TenantId { get; init; }
        public string? SubjectId { get; init; }
    }
}
