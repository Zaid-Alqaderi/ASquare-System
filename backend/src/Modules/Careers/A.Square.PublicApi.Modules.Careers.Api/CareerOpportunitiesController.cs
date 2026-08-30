using System.Globalization;
using A.Square.PublicApi.Modules.Careers.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace A.Square.PublicApi.Modules.Careers.Api;

[ApiController]
[Route("api/v1/career-opportunities")]
public sealed class CareerOpportunitiesController : ControllerBase
{
    private readonly IListCareerOpportunitiesQuery _listCareerOpportunitiesQuery;
    private readonly IGetCareerOpportunityBySlugQuery _getCareerOpportunityBySlugQuery;

    public CareerOpportunitiesController(
        IListCareerOpportunitiesQuery listCareerOpportunitiesQuery,
        IGetCareerOpportunityBySlugQuery getCareerOpportunityBySlugQuery)
    {
        _listCareerOpportunitiesQuery = listCareerOpportunitiesQuery;
        _getCareerOpportunityBySlugQuery = getCareerOpportunityBySlugQuery;
    }

    [HttpGet]
    [ProducesResponseType(typeof(CareerOpportunityPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CareerOpportunityPageDto>> ListAsync(
        CancellationToken cancellationToken)
    {
        if (!TryParseOptionalExactString(
                "department",
                out var departmentSlug,
                out var departmentError))
        {
            ModelState.AddModelError("department", departmentError);
            return ValidationProblem(ModelState);
        }

        if (!TryParseOptionalEngagementType(
                out var engagementType,
                out var engagementTypeError))
        {
            ModelState.AddModelError("engagementType", engagementTypeError);
            return ValidationProblem(ModelState);
        }

        if (!TryParsePositiveInt(
                "page",
                defaultValue: 1,
                maximum: null,
                out var page,
                out var pageError))
        {
            ModelState.AddModelError("page", pageError);
            return ValidationProblem(ModelState);
        }

        if (!TryParsePositiveInt(
                "pageSize",
                defaultValue: 12,
                maximum: 50,
                out var pageSize,
                out var pageSizeError))
        {
            ModelState.AddModelError("pageSize", pageSizeError);
            return ValidationProblem(ModelState);
        }

        var pageResult = await _listCareerOpportunitiesQuery.ExecuteAsync(
            departmentSlug,
            engagementType,
            page,
            pageSize,
            cancellationToken);

        if (pageResult is null)
        {
            return NotFound();
        }

        ApplyPublicCache();
        return Ok(pageResult);
    }

    [HttpGet("{slug}")]
    [ProducesResponseType(typeof(CareerOpportunityDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CareerOpportunityDetailDto>> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        var detail = await _getCareerOpportunityBySlugQuery.ExecuteAsync(
            slug,
            cancellationToken);

        if (detail is null)
        {
            return NotFound();
        }

        ApplyPublicCache();
        return Ok(detail);
    }

    private void ApplyPublicCache()
    {
        Response.GetTypedHeaders().CacheControl = new CacheControlHeaderValue
        {
            Public = true,
            MaxAge = TimeSpan.Zero,
            SharedMaxAge = TimeSpan.FromSeconds(30),
            MustRevalidate = true,
        };
    }

    private bool TryParseOptionalExactString(
        string name,
        out string? value,
        out string error)
    {
        value = null;
        error = $"The {name} filter is invalid.";

        var values = Request.Query[name];
        if (values.Count == 0)
        {
            return true;
        }

        if (values.Count != 1)
        {
            return false;
        }

        var raw = values[0];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        value = raw;
        return true;
    }

    private bool TryParseOptionalEngagementType(
        out string? value,
        out string error)
    {
        value = null;
        error = "The engagementType filter is invalid.";

        var values = Request.Query["engagementType"];
        if (values.Count == 0)
        {
            return true;
        }

        if (values.Count != 1)
        {
            return false;
        }

        var raw = values[0];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        // Exact allowlist only; no trimming, case folding, or aliases.
        if (!EngagementTypeAllowlist.IsAllowed(raw))
        {
            return false;
        }

        value = raw;
        return true;
    }

    private bool TryParsePositiveInt(
        string name,
        int defaultValue,
        int? maximum,
        out int value,
        out string error)
    {
        value = defaultValue;
        error = $"The {name} value is invalid.";

        var values = Request.Query[name];
        if (values.Count == 0)
        {
            return true;
        }

        if (values.Count != 1)
        {
            return false;
        }

        var raw = values[0];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        // Digits only: reject leading/trailing whitespace, signs, thousands separators.
        if (!int.TryParse(
                raw,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsed)
            || parsed < 1)
        {
            return false;
        }

        if (maximum is not null && parsed > maximum.Value)
        {
            return false;
        }

        value = parsed;
        return true;
    }
}
