using A.Square.InternalApi.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalApi.FunctionalTests;

[ApiController]
[Authorize]
[Route("api/v1/wp2-authorization-probe")]
public sealed class Wp2AuthorizationProbeController(IAuthorizationService authorization) : ControllerBase
{
    [HttpGet("capabilities/{capability}")]
    public async Task<IActionResult> Capability(string capability)
    {
        if (!InternalCapabilities.All.Contains(capability, StringComparer.Ordinal))
        {
            return NotFound();
        }

        var result = await authorization.AuthorizeAsync(User, null, capability);
        return result.Succeeded ? Ok() : Forbid();
    }

    [HttpGet("departments/{departmentId:guid}/{capability}/{resourceId:guid}")]
    public async Task<IActionResult> DepartmentResource(
        Guid departmentId,
        string capability,
        Guid resourceId)
    {
        _ = resourceId;
        if (capability is not InternalCapabilities.CareerApplicationRead
            and not InternalCapabilities.ServiceRequestRead)
        {
            return NotFound();
        }

        var resource = new DepartmentAuthorizationResource(departmentId);
        var result = await authorization.AuthorizeAsync(User, resource, capability);
        return result.Succeeded ? Ok() : NotFound();
    }

    [HttpGet("workflow/{applicationRole}/departments/{departmentId:guid}/{resourceId:guid}")]
    public async Task<IActionResult> WorkflowResource(
        WorkflowApplicationRole applicationRole,
        Guid departmentId,
        Guid resourceId)
    {
        _ = resourceId;
        if (!Enum.IsDefined(applicationRole))
        {
            return NotFound();
        }

        var resource = new DepartmentAuthorizationResource(departmentId);
        var result = await authorization.AuthorizeAsync(
            User,
            resource,
            WorkflowPolicyNames.For(applicationRole));
        return result.Succeeded ? Ok() : NotFound();
    }
}
