using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Workers.RotateWorkerSecret;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Route("internal-api/v1/workers")]
public sealed class InternalWorkersController(IRotateWorkerSecret rotateWorkerSecret) : ControllerBase
{
    [HttpPost("rotate")]
    public async Task<IActionResult> RotateAsync(CancellationToken cancellationToken)
    {
        if (HttpContext.Items[WorkerAuthenticationItems.WorkerId] is not Guid workerId)
        {
            return Unauthorized();
        }

        return this.FromRotateWorkerSecret(await rotateWorkerSecret.ExecuteAsync(workerId, cancellationToken));
    }
}
