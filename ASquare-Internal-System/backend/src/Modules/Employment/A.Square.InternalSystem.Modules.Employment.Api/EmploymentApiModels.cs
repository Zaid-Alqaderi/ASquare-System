using A.Square.InternalSystem.Modules.Employment.Application;

namespace A.Square.InternalSystem.Modules.Employment.Api;

public sealed class CreateEmployeeRequest
{
    public string? EmployeeNumber { get; set; }

    public string? DisplayName { get; set; }

    public string? WorkEmail { get; set; }

    public DateTimeOffset HiredAt { get; set; }

    public string? JobTitle { get; set; }

    public Guid? DepartmentId { get; set; }

    public string[] InitialRoleCodes { get; set; } = [EmploymentRoleCodes.Employee];

    public string? Reason { get; set; }
}

public sealed class EmployeeMutationRequest
{
    public long RowVersion { get; set; }

    public string? Reason { get; set; }
}

public sealed class PromoteEmployeeRequest
{
    public long RowVersion { get; set; }

    public string? JobTitle { get; set; }

    public string? Reason { get; set; }
}

public sealed class TransferEmployeeRequest
{
    public long RowVersion { get; set; }

    public Guid DepartmentId { get; set; }

    public string? Reason { get; set; }
}

public sealed class RoleMutationRequest
{
    public long RowVersion { get; set; }

    public string? Reason { get; set; }
}

public sealed class AssignRoleRequest
{
    public long RowVersion { get; set; }

    public string? RoleCode { get; set; }

    public string? Reason { get; set; }
}

public sealed class CommitteeMembershipRequest
{
    public long RowVersion { get; set; }

    public Guid OrganizationalGroupId { get; set; }

    public string? Reason { get; set; }
}

public sealed class RevokeCommitteeMembershipRequest
{
    public long RowVersion { get; set; }

    public string? Reason { get; set; }
}

public sealed class HandoverCeoRequest
{
    public Guid IncomingEmployeeId { get; set; }

    public long IncomingExpectedRowVersion { get; set; }

    public long OutgoingExpectedRowVersion { get; set; }

    public string? Reason { get; set; }
}
