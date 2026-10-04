using A.Square.InternalSystem.Website.Content.Application.Departments.GetDepartmentBySlug;
using A.Square.InternalSystem.Website.Content.Application.Departments.ListDepartments;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Content.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/departments")]
public sealed class DepartmentsController(
    IListDepartments listDepartments,
    IGetDepartmentBySlug getDepartmentBySlug) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken cancellationToken) =>
        Ok(await listDepartments.ExecuteAsync(cancellationToken));

    [HttpGet("{slug}")]
    public async Task<IActionResult> GetBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        var department = await getDepartmentBySlug.ExecuteAsync(slug, cancellationToken);
        return department is null ? NotFound() : Ok(department);
    }
}
