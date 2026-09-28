using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;
using A.Square.InternalSystem.Identity.Domain.MachineClients;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

/// <summary>
/// Secret Management: API Keys, Internal/Workers and Websites credentials — three categories of the same
/// <c>MachineClient</c>/<c>MachineClientCredential</c> pair that already backs the Main Website BFF client
/// (see <see cref="WebsiteApiClientController"/>). A secret is stored as a one-way hash and is only ever visible
/// in the response to Create or Rotate; list/detail endpoints return metadata and a masked prefix only.
/// </summary>
[ApiController]
[Route("api/internal/v1/secrets")]
public sealed class ManagedCredentialsController(
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver,
    IListManagedCredentials list,
    IGetManagedCredential get,
    ICreateManagedCredential create,
    IRotateManagedCredential rotate,
    IRevokeManagedCredential revoke,
    IGetManagedCredentialAuditHistory auditHistory) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = SecretsApiPolicies.Read)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> ListAsync(
        [FromQuery] MachineClientCategory category,
        [FromQuery] string? search,
        CancellationToken cancellationToken) =>
        this.From(await list.ExecuteAsync(new ListManagedCredentialsQuery(category, search), cancellationToken));

    [HttpGet("{id:guid}")]
    [Authorize(Policy = SecretsApiPolicies.Read)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> GetAsync(Guid id, CancellationToken cancellationToken) =>
        this.From(await get.ExecuteAsync(new GetManagedCredentialQuery(id), cancellationToken));

    [HttpGet("{id:guid}/audit")]
    [Authorize(Policy = SecretsApiPolicies.Read)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> GetAuditHistoryAsync(Guid id, CancellationToken cancellationToken) =>
        this.From(await auditHistory.ExecuteAsync(new GetManagedCredentialAuditHistoryQuery(id), cancellationToken));

    /// <summary>
    /// Creates a credential and returns its secret exactly once. Gated on Create; a separate Reveal check is not
    /// layered on top since creation and the one-time reveal are the same moment for a brand-new credential.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = SecretsApiPolicies.Create)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> CreateAsync(CreateManagedCredentialRequest request, CancellationToken cancellationToken)
    {
        var (employeeId, failure) = await ResolveCurrentEmployeeIdAsync(cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        return this.From(await create.ExecuteAsync(
            new CreateManagedCredentialCommand(
                request.Category,
                request.Name,
                request.Description,
                request.Consumer,
                request.Notes,
                request.ExpiresAt,
                employeeId!.Value),
            cancellationToken));
    }

    /// <summary>Rotates a credential (revoking every prior version immediately) and returns the new secret exactly once.</summary>
    [HttpPost("{id:guid}/rotate")]
    [Authorize(Policy = SecretsApiPolicies.Rotate)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> RotateAsync(Guid id, CancellationToken cancellationToken)
    {
        var (employeeId, failure) = await ResolveCurrentEmployeeIdAsync(cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        return this.From(await rotate.ExecuteAsync(
            new RotateManagedCredentialCommand(id, employeeId!.Value),
            cancellationToken));
    }

    [HttpPost("{id:guid}/revoke")]
    [Authorize(Policy = SecretsApiPolicies.Revoke)]
    public async Task<ActionResult> RevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        var (employeeId, failure) = await ResolveCurrentEmployeeIdAsync(cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        return this.From(await revoke.ExecuteAsync(new RevokeManagedCredentialCommand(id, employeeId!.Value), cancellationToken));
    }

    /// <summary>The same authenticated-employee resolution every minimal-API module uses (401 unauthenticated, 403 inactive).</summary>
    private async Task<(Guid? EmployeeId, ActionResult? Failure)> ResolveCurrentEmployeeIdAsync(CancellationToken cancellationToken)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        if (!identity.IsAuthenticated)
        {
            return (null, Unauthorized());
        }

        var context = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (context is null || !string.Equals(context.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return (null, Problem(
                detail: "Authentication is required.",
                statusCode: StatusCodes.Status403Forbidden,
                title: IdentityErrorCodes.Unauthorized));
        }

        return (context.EmployeeId, null);
    }
}
