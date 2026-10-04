using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Mfa.DisableMfa;
using A.Square.InternalSystem.Identity.Application.Mfa.RegenerateRecoveryCodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.NotExposed)]
[Route("api/v1/mfa")]
public sealed class MfaController(
    IDisableMfa disableMfa,
    IRegenerateRecoveryCodes regenerateRecoveryCodes) : ControllerBase
{
    [HttpPost("{employeeId:guid}/disable")]
    public async Task<IActionResult> DisableAsync(
        Guid employeeId,
        DisableMfaRequest request,
        CancellationToken cancellationToken) =>
        this.From(await disableMfa.ExecuteAsync(new DisableMfaCommand(employeeId, request.Password), cancellationToken));

    [HttpPost("{employeeId:guid}/recovery-codes")]
    public async Task<IActionResult> RegenerateAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await regenerateRecoveryCodes.ExecuteAsync(
            new RegenerateRecoveryCodesCommand(employeeId),
            cancellationToken));
}
