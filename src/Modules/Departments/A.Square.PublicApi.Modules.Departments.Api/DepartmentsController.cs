using A.Square.PublicApi.Modules.Departments.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace A.Square.PublicApi.Modules.Departments.Api;

[ApiController]
[Route("api/v1/departments")]
public sealed class DepartmentsController : ControllerBase
{
    private readonly IListDepartmentsQuery _listDepartmentsQuery;

    public DepartmentsController(IListDepartmentsQuery listDepartmentsQuery)
    {
        _listDepartmentsQuery = listDepartmentsQuery;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DepartmentListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DepartmentListItemDto>>> ListAsync(
        CancellationToken cancellationToken)
    {
        Response.GetTypedHeaders().CacheControl = new CacheControlHeaderValue
        {
            Public = true,
            MaxAge = TimeSpan.FromMinutes(5),
        };

        var departments = await _listDepartmentsQuery.ExecuteAsync(cancellationToken);
        return Ok(departments);
    }
}
