using A.Square.InternalSystem.Website.Submissions.Application.Settings.GetSubmissionSettings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Submissions.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/submission-settings")]
public sealed class SubmissionSettingsController(IGetSubmissionSettings getSubmissionSettings) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken) =>
        Ok(await getSubmissionSettings.ExecuteAsync(cancellationToken));
}
