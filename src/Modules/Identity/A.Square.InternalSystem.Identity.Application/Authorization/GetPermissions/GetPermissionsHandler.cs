using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Authorization.GetPermissions;

public sealed record EmployeePermissions(Guid EmployeeId, IReadOnlyList<string> Permissions);

public interface IGetPermissions
{
    Task<IdentityResult<EmployeePermissions>> ExecuteAsync(Guid employeeId, CancellationToken cancellationToken);
}

public sealed class GetPermissionsHandler(
    IEmployeeStore employees,
    IAuthorizationStore authorization) : IGetPermissions
{
    public async Task<IdentityResult<EmployeePermissions>> ExecuteAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(employeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<EmployeePermissions>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var permissions = await authorization.ListPermissionNamesAsync(employee.Id, cancellationToken);
        return IdentityResult<EmployeePermissions>.Success(new EmployeePermissions(employee.Id, permissions));
    }
}
