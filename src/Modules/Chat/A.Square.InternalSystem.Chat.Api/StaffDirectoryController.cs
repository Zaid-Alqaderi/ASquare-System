using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace A.Square.InternalSystem.Chat.Api;

[ApiController]
[Route("api/internal/v1/staff")]
[Authorize(Policy = ChatAuthorization.Use)]
[EnableRateLimiting(ChatRateLimitingPolicyNames.Operation)]
public sealed class StaffDirectoryController(
    IStaffDirectoryQuery directoryQuery,
    IChatActorResolver actorResolver) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<StaffDirectoryPageDto>> Search(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        if (await actorResolver.ResolveAsync(User, cancellationToken) is null)
        {
            return Unauthorized();
        }

        var rawSearch = search;
        search = search?.Trim();
        if (page is < 1 or > 2_000_000
            || pageSize is < 1 or > 100
            || Request.Query["search"].Count > 1
            || Request.Query["page"].Count > 1
            || Request.Query["pageSize"].Count > 1
            || rawSearch is not null && !string.Equals(rawSearch, search, StringComparison.Ordinal)
            || search?.Length > 100
            || search?.Any(char.IsControl) is true)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "ASQ-STAFF-DIRECTORY-INVALID-QUERY");
        }

        var result = await directoryQuery.SearchAsync(
            new StaffDirectorySearchQuery(string.IsNullOrWhiteSpace(search) ? null : search, page, pageSize),
            cancellationToken);
        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Status), title: result.ErrorCode);
    }

    private static int StatusFor(ChatOperationStatus status) => status switch
    {
        ChatOperationStatus.Validation => StatusCodes.Status400BadRequest,
        ChatOperationStatus.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}

