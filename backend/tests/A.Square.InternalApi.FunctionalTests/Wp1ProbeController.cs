using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalApi.FunctionalTests;

[ApiController]
[Authorize]
[Route("api/v1/wp1-probe")]
public sealed class Wp1ProbeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok" });

    [HttpGet("error")]
    public IActionResult Error() => throw new InvalidOperationException("Sensitive exception detail sentinel.");

    [HttpPost("validate")]
    public IActionResult Validate([FromBody] Wp1ProbeRequest request) => Ok(request);
}

public sealed record Wp1ProbeRequest([Required, StringLength(32, MinimumLength = 1)] string Name);
