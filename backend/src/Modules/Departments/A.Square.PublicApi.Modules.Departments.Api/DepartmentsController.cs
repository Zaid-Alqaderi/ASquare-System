using A.Square.PublicApi.Modules.Departments.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.PublicApi.Modules.Departments.Api;

[ApiController]
[Route("api/v1/departments")]
public sealed class DepartmentsController : ControllerBase
{
    private readonly IListDepartmentsQuery _listDepartmentsQuery;
    private readonly IGetDepartmentBySlugQuery _getDepartmentBySlugQuery;

    public DepartmentsController(
        IListDepartmentsQuery listDepartmentsQuery,
        IGetDepartmentBySlugQuery getDepartmentBySlugQuery)
    {
        _listDepartmentsQuery = listDepartmentsQuery;
        _getDepartmentBySlugQuery = getDepartmentBySlugQuery;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DepartmentListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DepartmentListItemDto>>> ListAsync(
        CancellationToken cancellationToken)
    {
        var departments = await _listDepartmentsQuery.ExecuteAsync(cancellationToken);

        Response.GetTypedHeaders().CacheControl =
            PublicReadCacheHeaders.ForSharedMaxAge(TimeSpan.FromSeconds(300));

        return Ok(departments);
    }

    [HttpGet("{slug}")]
    [ProducesResponseType(typeof(DepartmentDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DepartmentDetailDto>> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        var department = await _getDepartmentBySlugQuery.ExecuteAsync(slug, cancellationToken);
        if (department is null)
        {
            return NotFound();
        }

        Response.GetTypedHeaders().CacheControl =
            PublicReadCacheHeaders.ForSharedMaxAge(TimeSpan.FromSeconds(300));

        return Ok(department);
    }
}
