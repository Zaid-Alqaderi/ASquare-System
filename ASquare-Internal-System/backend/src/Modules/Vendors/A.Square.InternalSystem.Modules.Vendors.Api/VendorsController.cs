using A.Square.InternalSystem.Modules.Vendors.Application;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Modules.Vendors.Api;

[ApiController]
[Route("api/v1/vendors")]
public sealed class VendorsController : ControllerBase
{
    private const string CorrelationHeader = "X-Correlation-Id";
    private readonly IVendorEmployeeIdentityHandoff _identityHandoff;
    private readonly IVendorEmployeeIdentityResolver _identityResolver;
    private readonly IVendorService _vendors;

    public VendorsController(
        IVendorService vendors,
        IVendorEmployeeIdentityHandoff identityHandoff,
        IVendorEmployeeIdentityResolver identityResolver)
    {
        _vendors = vendors ?? throw new ArgumentNullException(nameof(vendors));
        _identityHandoff = identityHandoff ?? throw new ArgumentNullException(nameof(identityHandoff));
        _identityResolver = identityResolver ?? throw new ArgumentNullException(nameof(identityResolver));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VendorResponse>>> List(
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        var vendors = await _vendors.ListAsync(actor.EmployeeId, includeArchived, cancellationToken);
        return Ok(vendors.Select(VendorResponseMapper.Map).ToArray());
    }

    [HttpGet("{vendorId:guid}")]
    public async Task<ActionResult<VendorResponse>> Get(
        Guid vendorId,
        CancellationToken cancellationToken = default)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        return Ok(VendorResponseMapper.Map(
            await _vendors.GetAsync(actor.EmployeeId, vendorId, cancellationToken)));
    }

    [HttpPost]
    public async Task<ActionResult<VendorResponse>> Create(
        [FromBody] CreateVendorRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        var vendor = await _vendors.CreateAsync(
            new CreateVendorCommand(
                actor.EmployeeId,
                request.DisplayName ?? string.Empty,
                request.Category ?? string.Empty,
                request.Description,
                request.Address,
                request.InternalNotes,
                request.Status,
                MapContacts(request.Contacts ?? Array.Empty<VendorContactRequest>()),
                MapOfferings(request.ServiceOfferings ?? Array.Empty<VendorServiceOfferingRequest>()),
                MapLinks(request.Links ?? Array.Empty<VendorLinkRequest>()),
                GetCorrelationId()),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { vendorId = vendor.Id }, VendorResponseMapper.Map(vendor));
    }

    [HttpPut("{vendorId:guid}")]
    public async Task<ActionResult<VendorResponse>> Update(
        Guid vendorId,
        [FromBody] UpdateVendorRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        var vendor = await _vendors.UpdateAsync(
            new UpdateVendorCommand(
                actor.EmployeeId,
                vendorId,
                request.RowVersion,
                request.DisplayName ?? string.Empty,
                request.Category ?? string.Empty,
                request.Description,
                request.Address,
                request.InternalNotes,
                request.Status,
                MapContacts(request.Contacts ?? Array.Empty<VendorContactRequest>()),
                MapOfferings(request.ServiceOfferings ?? Array.Empty<VendorServiceOfferingRequest>()),
                MapLinks(request.Links ?? Array.Empty<VendorLinkRequest>()),
                GetCorrelationId()),
            cancellationToken);
        return Ok(VendorResponseMapper.Map(vendor));
    }

    [HttpPost("{vendorId:guid}/archive")]
    public Task<ActionResult<VendorResponse>> Archive(
        Guid vendorId,
        [FromBody] VendorMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            actorId => _vendors.ArchiveAsync(
                new VendorMutationCommand(actorId, vendorId, request.RowVersion, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    [HttpPost("{vendorId:guid}/restore")]
    public Task<ActionResult<VendorResponse>> Restore(
        Guid vendorId,
        [FromBody] VendorMutationRequest request,
        CancellationToken cancellationToken = default) =>
        Mutate(
            actorId => _vendors.RestoreAsync(
                new VendorMutationCommand(actorId, vendorId, request.RowVersion, GetCorrelationId()),
                cancellationToken),
            cancellationToken);

    private async Task<ActionResult<VendorResponse>> Mutate(
        Func<Guid, Task<VendorSnapshot>> action,
        CancellationToken cancellationToken)
    {
        var actor = await ResolveEmployeeIdAsync(cancellationToken);
        if (!actor.Resolved)
        {
            return Unauthorized();
        }

        var result = await action(actor.EmployeeId);
        return Ok(VendorResponseMapper.Map(result));
    }

    private Guid GetCorrelationId() =>
        Guid.TryParse(Request.Headers[CorrelationHeader].ToString(), out var correlationId)
            && correlationId != Guid.Empty
            ? correlationId
            : Guid.NewGuid();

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

    private static VendorContactInput[] MapContacts(IEnumerable<VendorContactRequest> requests) =>
        requests.Select(request =>
        {
            if (request is null)
            {
                throw new VendorValidationException("A vendor contact is required.");
            }

            return new VendorContactInput(
                request.Id,
                request.FullName ?? string.Empty,
                request.JobTitle,
                request.Email,
                request.PhoneNumber,
                request.IsPrimary);
        }).ToArray();

    private static VendorServiceOfferingInput[] MapOfferings(IEnumerable<VendorServiceOfferingRequest> requests) =>
        requests.Select(request =>
        {
            if (request is null)
            {
                throw new VendorValidationException("A vendor service offering is required.");
            }

            return new VendorServiceOfferingInput(
                request.Id,
                request.ServiceName ?? string.Empty,
                request.Description);
        }).ToArray();

    private static VendorLinkInput[] MapLinks(IEnumerable<VendorLinkRequest> requests) =>
        requests.Select(request =>
        {
            if (request is null)
            {
                throw new VendorValidationException("A vendor link is required.");
            }

            return new VendorLinkInput(
                request.Id,
                request.LinkType ?? string.Empty,
                request.Url ?? string.Empty);
        }).ToArray();
}
