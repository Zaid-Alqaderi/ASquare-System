using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Employees.CreateEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.GetEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.ListEmployees;
using A.Square.InternalSystem.Identity.Application.Employees.OffboardEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.ReactivateEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.SuspendEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.UpdateEmployee;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[AllowAnonymous]
[DevelopmentOnly]
[Route("api/v1/employees")]
public sealed class EmployeesController(
    ICreateEmployee createEmployee,
    IListEmployees listEmployees,
    IGetEmployee getEmployee,
    IUpdateEmployee updateEmployee,
    ISuspendEmployee suspendEmployee,
    IReactivateEmployee reactivateEmployee,
    IOffboardEmployee offboardEmployee) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CreateAsync(CreateEmployeeRequest request, CancellationToken cancellationToken) =>
        this.CreatedFrom(
            await createEmployee.ExecuteAsync(
                new CreateEmployeeCommand(request.Email, request.FirstName, request.LastName, request.DepartmentId),
                cancellationToken),
            "/api/v1/employees");

    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken cancellationToken) =>
        this.From(await listEmployees.ExecuteAsync(cancellationToken));

    [HttpGet("{employeeId:guid}")]
    public async Task<IActionResult> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await getEmployee.ExecuteAsync(employeeId, cancellationToken));

    [HttpPut("{employeeId:guid}")]
    public async Task<IActionResult> UpdateAsync(
        Guid employeeId,
        UpdateEmployeeRequest request,
        CancellationToken cancellationToken) =>
        this.From(await updateEmployee.ExecuteAsync(
            new UpdateEmployeeCommand(employeeId, request.FirstName, request.LastName, request.DepartmentId, request.Email),
            cancellationToken));

    [HttpPost("{employeeId:guid}/suspend")]
    public async Task<IActionResult> SuspendAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await suspendEmployee.ExecuteAsync(new SuspendEmployeeCommand(employeeId), cancellationToken));

    [HttpPost("{employeeId:guid}/reactivate")]
    public async Task<IActionResult> ReactivateAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await reactivateEmployee.ExecuteAsync(new ReactivateEmployeeCommand(employeeId), cancellationToken));

    [HttpPost("{employeeId:guid}/offboard")]
    public async Task<IActionResult> OffboardAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await offboardEmployee.ExecuteAsync(new OffboardEmployeeCommand(employeeId), cancellationToken));
}
