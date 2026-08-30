using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace A.Square.PublicApi.Modules.Submissions.Api;

[ApiController]
[Route("api/v1/submission-settings")]
public sealed class SubmissionSettingsController : ControllerBase
{
    private readonly IGetSubmissionSettingsQuery _query;

    public SubmissionSettingsController(IGetSubmissionSettingsQuery query)
    {
        _query = query;
    }

    [HttpGet]
    [ProducesResponseType(typeof(SubmissionSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public IActionResult Get()
    {
        Response.GetTypedHeaders().CacheControl = new CacheControlHeaderValue
        {
            NoStore = true,
        };

        var result = _query.Execute();
        if (!result.CanProduceRepresentation || result.Settings is null)
        {
            return SubmissionProblem.From(HttpContext, SubmissionException.DependencyUnavailable());
        }

        return Ok(result.Settings);
    }
}
