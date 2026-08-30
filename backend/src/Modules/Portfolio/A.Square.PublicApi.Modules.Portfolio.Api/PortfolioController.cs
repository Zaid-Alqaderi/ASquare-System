using System.Globalization;
using A.Square.PublicApi.Modules.Portfolio.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace A.Square.PublicApi.Modules.Portfolio.Api;

[ApiController]
[Route("api/v1/portfolio")]
public sealed class PortfolioController : ControllerBase
{
    private readonly IListPortfolioItemsQuery _listPortfolioItemsQuery;

    public PortfolioController(IListPortfolioItemsQuery listPortfolioItemsQuery)
    {
        _listPortfolioItemsQuery = listPortfolioItemsQuery;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PortfolioPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PortfolioPageDto>> ListAsync(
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

        if (!TryParseOptionalBoolean(
                "featured",
                out var featured,
                out var featuredError))
        {
            ModelState.AddModelError("featured", featuredError);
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

        var pageResult = await _listPortfolioItemsQuery.ExecuteAsync(
            departmentSlug,
            featured,
            page,
            pageSize,
            cancellationToken);

        if (pageResult is null)
        {
            return NotFound();
        }

        Response.GetTypedHeaders().CacheControl = new CacheControlHeaderValue
        {
            Public = true,
            MaxAge = TimeSpan.FromMinutes(5),
        };

        return Ok(pageResult);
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

    private bool TryParseOptionalBoolean(
        string name,
        out bool? value,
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

        // Exact documented literals only; no case folding or alternate boolean forms.
        if (string.Equals(raw, "true", StringComparison.Ordinal))
        {
            value = true;
            return true;
        }

        if (string.Equals(raw, "false", StringComparison.Ordinal))
        {
            value = false;
            return true;
        }

        return false;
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
