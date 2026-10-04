using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Employees.GetCurrentEmployee;

/// <summary>
/// The signed-in employee as the browser sees it (<c>GET /api/v1/me</c>). Everything except the credential
/// check comes from Organization's <c>employees</c> row; the display name is split into first and last name
/// for the existing response contract.
/// </summary>
public sealed record CurrentEmployeeDetails(
    Guid EmployeeId,
    string Email,
    string FirstName,
    string LastName,
    string Status);

public interface IGetCurrentEmployee
{
    Task<IdentityResult<CurrentEmployeeDetails>> ExecuteAsync(Guid employeeId, CancellationToken cancellationToken);
}

public sealed class GetCurrentEmployeeHandler(IEmployeeDirectory employees) : IGetCurrentEmployee
{
    public async Task<IdentityResult<CurrentEmployeeDetails>> ExecuteAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(employeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<CurrentEmployeeDetails>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var displayName = employee.DisplayName.Trim();
        var split = displayName.IndexOf(' ', StringComparison.Ordinal);
        var firstName = split < 0 ? displayName : displayName[..split];
        var lastName = split < 0 ? string.Empty : displayName[(split + 1)..].Trim();
        return IdentityResult<CurrentEmployeeDetails>.Success(new CurrentEmployeeDetails(
            employee.EmployeeId,
            employee.WorkEmail,
            firstName,
            lastName,
            employee.Status.ToString()));
    }
}
