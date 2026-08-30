using A.Square.PublicApi.Modules.Departments.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.PublicApi.Modules.Departments.Api;

[ApiController]
[Route("api/v1/services")]
public sealed class ServicesController : ControllerBase
{
    private readonly IListServicesQuery _listServicesQuery;

    public ServicesController(IListServicesQuery listServicesQuery)
    {
        _listServicesQuery = listServicesQuery;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ServiceListItemDto>>> ListAsync(
        CancellationToken cancellationToken)
    {
        var departmentValues = Request.Query["department"];

        string? departmentSlug;
        if (departmentValues.Count == 0)
        {
            departmentSlug = null;
        }
        else if (departmentValues.Count == 1)
        {
            var value = departmentValues[0];
            if (string.IsNullOrWhiteSpace(value))
            {
                ModelState.AddModelError(
                    "department",
                    "The department filter is invalid.");
                return ValidationProblem(ModelState);
            }

            departmentSlug = value;
        }
        else
        {
            ModelState.AddModelError(
                "department",
                "The department filter is invalid.");
            return ValidationProblem(ModelState);
        }

        var services = await _listServicesQuery.ExecuteAsync(departmentSlug, cancellationToken);
        if (services is null)
        {
            return NotFound();
        }

        Response.GetTypedHeaders().CacheControl =
            PublicReadCacheHeaders.ForSharedMaxAge(TimeSpan.FromSeconds(300));

        return Ok(services);
    }
}
