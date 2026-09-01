using System.Text.Json;
using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Vendors.Domain;

namespace A.Square.InternalSystem.Modules.Vendors.Application;

public sealed class VendorDirectoryService : IVendorService
{
    private readonly IVendorRepository _repository;
    private readonly IVendorAuthorization _authorization;
    private readonly VendorValidator _validator;
    private readonly TimeProvider _timeProvider;

    public VendorDirectoryService(
        IVendorRepository repository,
        IVendorAuthorization authorization,
        VendorValidator validator,
        TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<IReadOnlyList<VendorSnapshot>> ListAsync(
        Guid actorEmployeeId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        await RequireViewAsync(actorEmployeeId, cancellationToken);
        return await _repository.ListAsync(includeArchived, cancellationToken);
    }

    public async Task<VendorSnapshot> GetAsync(
        Guid actorEmployeeId,
        Guid vendorId,
        CancellationToken cancellationToken)
    {
        await RequireViewAsync(actorEmployeeId, cancellationToken);
        return await RequireVendorAsync(vendorId, cancellationToken);
    }

    public async Task<VendorSnapshot> CreateAsync(
        CreateVendorCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireManageAsync(command.ActorEmployeeId, cancellationToken);
        var draft = ValidateVendor(command, command.Contacts, command.ServiceOfferings, command.Links);
        var now = _timeProvider.GetUtcNow();
        var vendor = new Vendor(
            Guid.NewGuid(),
            draft.DisplayName,
            draft.Category,
            draft.Description,
            draft.Address,
            draft.InternalNotes,
            draft.Status,
            command.ActorEmployeeId,
            now);
        var contacts = BuildContacts(vendor.Id, command.Contacts, now, assignIds: true);
        var offerings = BuildOfferings(vendor.Id, command.ServiceOfferings, now, assignIds: true);
        var links = BuildLinks(vendor.Id, command.Links, now, assignIds: true);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "VendorCreated",
            vendor.Id,
            null,
            new { vendor.DisplayName, vendor.Category, vendor.Status },
            command.CorrelationId,
            now);

        await _repository.CreateAsync(vendor, contacts, offerings, links, audit, cancellationToken);
        return await RequireVendorAsync(vendor.Id, cancellationToken);
    }

    public async Task<VendorSnapshot> UpdateAsync(
        UpdateVendorCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireManageAsync(command.ActorEmployeeId, cancellationToken);
        var current = await RequireVendorAsync(command.VendorId, cancellationToken);
        if (current.Status == VendorStatus.Archived)
        {
            throw new VendorValidationException("An archived vendor must be restored before it can be updated.");
        }

        EnsureExpectedVersion(current.RowVersion, command.ExpectedRowVersion);
        var draft = ValidateVendor(command, command.Contacts, command.ServiceOfferings, command.Links);
        var now = _timeProvider.GetUtcNow();
        var vendorValues = new Vendor(
            current.Id,
            draft.DisplayName,
            draft.Category,
            draft.Description,
            draft.Address,
            draft.InternalNotes,
            draft.Status,
            current.CreatedByEmployeeId,
            current.CreatedAt);
        var contacts = BuildContacts(current.Id, command.Contacts, now, assignIds: false);
        var offerings = BuildOfferings(current.Id, command.ServiceOfferings, now, assignIds: false);
        var links = BuildLinks(current.Id, command.Links, now, assignIds: false);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "VendorUpdated",
            current.Id,
            current,
            new { draft.DisplayName, draft.Category, draft.Status },
            command.CorrelationId,
            now);

        await _repository.UpdateAsync(
            current.Id,
            command.ExpectedRowVersion,
            vendorValues,
            contacts,
            offerings,
            links,
            now,
            audit,
            cancellationToken);
        return await RequireVendorAsync(current.Id, cancellationToken);
    }

    public async Task<VendorSnapshot> ArchiveAsync(
        VendorMutationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireManageAsync(command.ActorEmployeeId, cancellationToken);
        var current = await RequireVendorAsync(command.VendorId, cancellationToken);
        if (current.Status == VendorStatus.Archived)
        {
            return current;
        }

        EnsureExpectedVersion(current.RowVersion, command.ExpectedRowVersion);
        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "VendorArchived",
            current.Id,
            new { current.Status },
            new { status = VendorStatus.Archived },
            command.CorrelationId,
            now);
        await _repository.ArchiveAsync(
            current.Id,
            command.ExpectedRowVersion,
            command.ActorEmployeeId,
            now,
            audit,
            cancellationToken);
        return await RequireVendorAsync(current.Id, cancellationToken);
    }

    public async Task<VendorSnapshot> RestoreAsync(
        VendorMutationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await RequireManageAsync(command.ActorEmployeeId, cancellationToken);
        var current = await RequireVendorAsync(command.VendorId, cancellationToken);
        if (current.Status != VendorStatus.Archived)
        {
            return current;
        }

        EnsureExpectedVersion(current.RowVersion, command.ExpectedRowVersion);
        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "VendorRestored",
            current.Id,
            new { current.Status, current.ArchivedAt, current.ArchivedByEmployeeId },
            new { status = VendorStatus.Active },
            command.CorrelationId,
            now);
        await _repository.RestoreAsync(
            current.Id,
            command.ExpectedRowVersion,
            now,
            audit,
            cancellationToken);
        return await RequireVendorAsync(current.Id, cancellationToken);
    }

    private async Task<VendorAuthorizationSnapshot> RequireViewAsync(
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        var actor = await _authorization.GetAsync(actorEmployeeId, cancellationToken);
        if (actor is not { CanView: true })
        {
            throw new VendorAccessDeniedException();
        }

        return actor;
    }

    private async Task<VendorAuthorizationSnapshot> RequireManageAsync(
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        var actor = await _authorization.GetAsync(actorEmployeeId, cancellationToken);
        if (actor is not { CanManage: true })
        {
            throw new VendorAccessDeniedException();
        }

        return actor;
    }

    private async Task<VendorSnapshot> RequireVendorAsync(
        Guid vendorId,
        CancellationToken cancellationToken) =>
        await _repository.GetAsync(vendorId, cancellationToken)
        ?? throw new VendorNotFoundException();

    private VendorDraft ValidateVendor(
        CreateVendorCommand command,
        IReadOnlyCollection<VendorContactInput> contacts,
        IReadOnlyCollection<VendorServiceOfferingInput> offerings,
        IReadOnlyCollection<VendorLinkInput> links) =>
        ValidateVendor(command.DisplayName, command.Category, command.Description, command.Address, command.InternalNotes, command.Status, contacts, offerings, links);

    private VendorDraft ValidateVendor(
        UpdateVendorCommand command,
        IReadOnlyCollection<VendorContactInput> contacts,
        IReadOnlyCollection<VendorServiceOfferingInput> offerings,
        IReadOnlyCollection<VendorLinkInput> links) =>
        ValidateVendor(command.DisplayName, command.Category, command.Description, command.Address, command.InternalNotes, command.Status, contacts, offerings, links);

    private VendorDraft ValidateVendor(
        string displayName,
        string category,
        string? description,
        string? address,
        string? internalNotes,
        VendorStatus status,
        IReadOnlyCollection<VendorContactInput> contacts,
        IReadOnlyCollection<VendorServiceOfferingInput> offerings,
        IReadOnlyCollection<VendorLinkInput> links)
    {
        _validator.ValidateCollectionSizes(contacts, offerings, links);
        foreach (var contact in contacts)
        {
            _validator.ValidateContact(contact);
        }

        VendorValidator.ValidateAtMostOnePrimary(contacts);

        foreach (var offering in offerings)
        {
            _validator.ValidateServiceOffering(offering);
        }

        foreach (var link in links)
        {
            _validator.ValidateLink(link);
        }

        return _validator.ValidateVendor(displayName, category, description, address, internalNotes, status);
    }

    private VendorContact[] BuildContacts(
        Guid vendorId,
        IReadOnlyCollection<VendorContactInput> inputs,
        DateTimeOffset createdAt,
        bool assignIds) =>
        inputs.Select(input =>
        {
            var draft = _validator.ValidateContact(input);
            var id = input.Id.GetValueOrDefault();
            if (assignIds)
            {
                if (input.Id is not null)
                {
                    throw new VendorValidationException("New vendor contacts must not specify an id.");
                }

                id = Guid.NewGuid();
            }
            else if (input.Id is Guid suppliedId && suppliedId == Guid.Empty)
            {
                throw new VendorValidationException("An existing vendor contact id cannot be empty.");
            }

            return new VendorContact(id, vendorId, draft.FullName, draft.JobTitle, draft.Email, draft.PhoneNumber, draft.IsPrimary, createdAt);
        }).ToArray();

    private VendorServiceOffering[] BuildOfferings(
        Guid vendorId,
        IReadOnlyCollection<VendorServiceOfferingInput> inputs,
        DateTimeOffset createdAt,
        bool assignIds) =>
        inputs.Select(input =>
        {
            var draft = _validator.ValidateServiceOffering(input);
            var id = input.Id.GetValueOrDefault();
            if (assignIds)
            {
                if (input.Id is not null)
                {
                    throw new VendorValidationException("New vendor offerings must not specify an id.");
                }

                id = Guid.NewGuid();
            }
            else if (input.Id is Guid suppliedId && suppliedId == Guid.Empty)
            {
                throw new VendorValidationException("An existing vendor offering id cannot be empty.");
            }

            return new VendorServiceOffering(id, vendorId, draft.ServiceName, draft.Description, createdAt);
        }).ToArray();

    private VendorLink[] BuildLinks(
        Guid vendorId,
        IReadOnlyCollection<VendorLinkInput> inputs,
        DateTimeOffset createdAt,
        bool assignIds) =>
        inputs.Select(input =>
        {
            var draft = _validator.ValidateLink(input);
            var id = input.Id.GetValueOrDefault();
            if (assignIds)
            {
                if (input.Id is not null)
                {
                    throw new VendorValidationException("New vendor links must not specify an id.");
                }

                id = Guid.NewGuid();
            }
            else if (input.Id is Guid suppliedId && suppliedId == Guid.Empty)
            {
                throw new VendorValidationException("An existing vendor link id cannot be empty.");
            }

            return new VendorLink(id, vendorId, draft.LinkType, draft.Url, createdAt);
        }).ToArray();

    private static void EnsureExpectedVersion(long actual, long expected)
    {
        if (actual != expected)
        {
            throw new VendorConcurrencyException();
        }
    }

    private static AuditEvent CreateAudit(
        Guid actorEmployeeId,
        string operation,
        Guid targetId,
        object? before,
        object? after,
        Guid correlationId,
        DateTimeOffset occurredAt) =>
        new(
            Guid.NewGuid(),
            actorEmployeeId,
            operation,
            "vendor",
            targetId,
            before is null ? null : JsonSerializer.Serialize(before),
            after is null ? null : JsonSerializer.Serialize(after),
            correlationId,
            occurredAt);
}
