using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Activation.ActivateEmployee;
using A.Square.InternalSystem.Identity.Application.Activation.CreateActivation;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Route("api/v1/activation")]
public sealed class ActivationController(
    ICreateActivation createActivation,
    IActivateEmployee activateEmployee) : ControllerBase
{
    [HttpPost("{employeeId:guid}")]
    public async Task<IActionResult> CreateAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await createActivation.ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken));

    [HttpPost("complete")]
    public async Task<IActionResult> ActivateAsync(ActivateEmployeeRequest request, CancellationToken cancellationToken) =>
        this.From(await activateEmployee.ExecuteAsync(new ActivateEmployeeCommand(request.Token), cancellationToken));
}
