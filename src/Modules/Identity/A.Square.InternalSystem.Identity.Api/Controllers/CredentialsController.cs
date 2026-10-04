using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Credentials.AdministerCredential;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

/// <summary>
/// An administrator suspends or restores an employee's credential (credential-level state, D-028; employment status is
/// Organization's and is not touched). The caller is the signed-in employee resolved from trusted database state, and
/// <see cref="IAdministerCredential"/> decides from their roles: CEO or global Administration, never on themselves,
/// and only the CEO may suspend the CEO or a global Administration holder (either may restore them). Refusals are audited.
/// </summary>
[ApiController]
[Authorize(Policy = InternalAuthorizationPolicies.AuthenticatedInternalUser)]
[Route("api/v1/credentials")]
public sealed class CredentialsController(
    ICurrentEmployeeAccessor currentEmployee,
    IAdministerCredential administerCredential) : ControllerBase
{
    [HttpPost("{employeeId:guid}/suspend")]
    public Task<IActionResult> SuspendAsync(Guid employeeId, CancellationToken cancellationToken) =>
        AdministerAsync(employeeId, AdministerCredentialAction.Suspend, cancellationToken);

    [HttpPost("{employeeId:guid}/restore")]
    public Task<IActionResult> RestoreAsync(Guid employeeId, CancellationToken cancellationToken) =>
        AdministerAsync(employeeId, AdministerCredentialAction.Restore, cancellationToken);

    private async Task<IActionResult> AdministerAsync(
        Guid employeeId,
        AdministerCredentialAction action,
        CancellationToken cancellationToken)
    {
        var actor = await currentEmployee.GetAsync(cancellationToken);
        if (actor is null)
        {
            return this.From(IdentityResult.Failure(
                IdentityErrorCodes.Forbidden,
                "The caller is not an active employee."));
        }

        return this.From(await administerCredential.ExecuteAsync(
            new AdministerCredentialCommand(actor, employeeId, action),
            cancellationToken));
    }
}
