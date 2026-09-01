using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Application;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Modules.Employment.Api;

[ApiController]
[Route("api/v1/employment")]
public sealed class EmploymentController : ControllerBase
{
    private const string CorrelationHeader = "X-Correlation-Id";
    private const string OperationHeader = "X-Operation-Id";
    private readonly IEmploymentEmployeeIdentityHandoff _identityHandoff;
    private readonly IEmploymentEmployeeIdentityResolver _identityResolver;
    private readonly IEmploymentService _employment;

    public EmploymentController(
        IEmploymentService employment,
        IEmploymentEmployeeIdentityHandoff identityHandoff,
        IEmploymentEmployeeIdentityResolver identityResolver)
    {
        _employment = employment ?? throw new ArgumentNullException(nameof(employment));
        _identityHandoff = identityHandoff ?? throw new ArgumentNullException(nameof(identityHandoff));
        _identityResolver = identityResolver ?? throw new ArgumentNullException(nameof(identityResolver));
    }

    [HttpGet("employees")]
    public async Task<ActionResult<IReadOnlyList<EmploymentEmployeeResponse>>> List(
        CancellationToken cancellationToken = default)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        var employees = await _employment.ListAsync(actor.EmployeeId, cancellationToken);
        return Ok(employees.Select(EmploymentResponseMapper.Map).ToArray());
    }

    [HttpGet("employees/{employeeId:guid}")]
    public async Task<ActionResult<EmploymentEmployeeResponse>> Get(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        return Ok(EmploymentResponseMapper.Map(
            await _employment.GetAsync(actor.EmployeeId, employeeId, cancellationToken)));
    }

    [HttpPost("employees")]
    public async Task<ActionResult<EmploymentEmployeeResponse>> Create(
        [FromBody] CreateEmployeeRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        var employee = await _employment.CreateAsync(
            new CreateEmployeeCommand(
                actor.EmployeeId,
                request.EmployeeNumber ?? string.Empty,
                request.DisplayName ?? string.Empty,
                request.WorkEmail ?? string.Empty,
                request.HiredAt,
                request.JobTitle ?? string.Empty,
                request.DepartmentId,
                request.InitialRoleCodes,
                request.Reason ?? string.Empty,
                GetOperationId(),
                GetCorrelationId()),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { employeeId = employee.Id }, EmploymentResponseMapper.Map(employee));
    }

    [HttpPost("employees/{employeeId:guid}/activate")]
    public Task<ActionResult<EmploymentEmployeeResponse>> Activate(
        Guid employeeId,
        [FromBody] EmployeeMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.ActivateAsync(
                new EmployeeMutationCommand(actorId, employeeId, request.RowVersion, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/deactivate")]
    public Task<ActionResult<EmploymentEmployeeResponse>> Deactivate(
        Guid employeeId,
        [FromBody] EmployeeMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.DeactivateAsync(
                new EmployeeMutationCommand(actorId, employeeId, request.RowVersion, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/reactivate")]
    public Task<ActionResult<EmploymentEmployeeResponse>> Reactivate(
        Guid employeeId,
        [FromBody] EmployeeMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.ReactivateAsync(
                new EmployeeMutationCommand(actorId, employeeId, request.RowVersion, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/promote")]
    public Task<ActionResult<EmploymentEmployeeResponse>> Promote(
        Guid employeeId,
        [FromBody] PromoteEmployeeRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.PromoteAsync(
                new PromoteEmployeeCommand(actorId, employeeId, request.RowVersion, request.JobTitle ?? string.Empty, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/transfer")]
    public Task<ActionResult<EmploymentEmployeeResponse>> Transfer(
        Guid employeeId,
        [FromBody] TransferEmployeeRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.TransferAsync(
                new TransferEmployeeCommand(actorId, employeeId, request.RowVersion, request.DepartmentId, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/department/revoke")]
    public Task<ActionResult<EmploymentEmployeeResponse>> RevokeDepartment(
        Guid employeeId,
        [FromBody] EmployeeMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.RevokeDepartmentAsync(
                new EmployeeMutationCommand(actorId, employeeId, request.RowVersion, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/roles")]
    public Task<ActionResult<EmploymentEmployeeResponse>> AssignRole(
        Guid employeeId,
        [FromBody] AssignRoleRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.AssignRoleAsync(
                new AssignRoleCommand(actorId, employeeId, request.RowVersion, request.RoleCode ?? string.Empty, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/roles/{roleCode}/revoke")]
    public Task<ActionResult<EmploymentEmployeeResponse>> RevokeRole(
        Guid employeeId,
        string roleCode,
        [FromBody] RoleMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.RevokeRoleAsync(
                new RevokeRoleCommand(actorId, employeeId, request.RowVersion, roleCode, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/committee-memberships")]
    public Task<ActionResult<EmploymentEmployeeResponse>> AssignCommitteeMembership(
        Guid employeeId,
        [FromBody] CommitteeMembershipRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.AssignCommitteeMembershipAsync(
                new AssignCommitteeMembershipCommand(actorId, employeeId, request.RowVersion, request.OrganizationalGroupId, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("employees/{employeeId:guid}/committee-memberships/{organizationalGroupId:guid}/revoke")]
    public Task<ActionResult<EmploymentEmployeeResponse>> RevokeCommitteeMembership(
        Guid employeeId,
        Guid organizationalGroupId,
        [FromBody] RevokeCommitteeMembershipRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.RevokeCommitteeMembershipAsync(
                new RevokeCommitteeMembershipCommand(actorId, employeeId, organizationalGroupId, request.RowVersion, request.Reason ?? string.Empty, operationId, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("ceo/handover")]
    public Task<ActionResult<EmploymentEmployeeResponse>> HandoverCeo(
        [FromBody] HandoverCeoRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            (actorId, operationId) => _employment.HandoverCeoAsync(
                new HandoverCeoCommand(
                    actorId,
                    request.OutgoingExpectedRowVersion,
                    request.IncomingEmployeeId,
                    request.IncomingExpectedRowVersion,
                    request.Reason ?? string.Empty,
                    operationId,
                    GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    private async Task<ActionResult<EmploymentEmployeeResponse>> Mutate(
        Func<Guid, Guid, Task<EmploymentEmployeeSnapshot>> action,
        CancellationToken cancellationToken)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        var result = await action(actor.EmployeeId, GetOperationId());
        return Ok(EmploymentResponseMapper.Map(result));
    }

    private Guid GetCorrelationId() =>
        Guid.TryParse(Request.Headers[CorrelationHeader].ToString(), out var correlationId)
            && correlationId != Guid.Empty
            ? correlationId
            : Guid.NewGuid();

    private Guid GetOperationId()
    {
        if (!Guid.TryParse(Request.Headers[OperationHeader].ToString(), out var operationId)
            || operationId == Guid.Empty)
        {
            throw new EmploymentValidationException($"A valid {OperationHeader} header is required for employment operations.");
        }

        return operationId;
    }

    private async Task<(bool Resolved, Guid EmployeeId)> ResolveEmployeeIdAsync(
        CancellationToken cancellationToken)
    {
        if (!_identityHandoff.TryGetExternalSubject(HttpContext, out var subject))
        {
            return (false, default);
        }

        var employeeId = await _identityResolver.ResolveAsync(subject, cancellationToken);
        return employeeId is null ? (false, default) : (true, employeeId.Value);
    }
}
