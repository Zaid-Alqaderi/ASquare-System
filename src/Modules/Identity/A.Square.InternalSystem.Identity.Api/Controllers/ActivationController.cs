using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Activation.CreateActivation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[AllowAnonymous]
[DevelopmentOnly]
[Route("api/v1/activation")]
public sealed class ActivationController(ICreateActivation createActivation) : ControllerBase
{
    [HttpPost("{employeeId:guid}")]
    public async Task<IActionResult> CreateAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await createActivation.ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken));
}
