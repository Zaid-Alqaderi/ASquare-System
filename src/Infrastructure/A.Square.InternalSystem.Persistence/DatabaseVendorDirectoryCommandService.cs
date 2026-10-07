using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseVendorDirectoryCommandService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : IVendorDirectoryCommandService
{
    public async Task<VendorCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        VendorCreateDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (!VendorDirectoryAuthorization.IsManagedDepartment(document.DepartmentId) ||
            !VendorDirectoryAuthorization.CanManage(caller, document.DepartmentId))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                VendorDirectoryAuditCodes.VendorCreateDenied,
                resourceId: null,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new VendorCreateResult.Denied();
        }

        var now = timeProvider.GetUtcNow();
        var vendorId = Guid.NewGuid();
        var vendor = new Vendor(
            vendorId,
            document.DisplayName,
            document.Category,
            document.Description,
            document.Address,
            document.InternalNotes,
            document.Status,
            caller.EmployeeId,
            now,
            Guid.NewGuid(),
            document.DepartmentId);

        foreach (var contact in document.Contacts)
        {
            vendor.Contacts.Add(new VendorContact(
                Guid.NewGuid(),
                vendorId,
                contact.FullName,
                contact.JobTitle,
                contact.Email,
                contact.PhoneNumber,
                contact.IsPrimary,
                now));
        }

        foreach (var offering in document.ServiceOfferings)
        {
            vendor.ServiceOfferings.Add(new VendorServiceOffering(
                Guid.NewGuid(),
                vendorId,
                offering.ServiceName,
                offering.Description,
                now));
        }

        foreach (var link in document.Links)
        {
            vendor.Links.Add(new VendorLink(
                Guid.NewGuid(),
                vendorId,
                link.LinkType,
                link.Url,
                now));
        }

        database.Vendors.Add(vendor);
        var after = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(vendor);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    VendorDirectoryAuditCodes.ModuleCode,
                    VendorDirectoryAuditCodes.VendorCreated,
                    VendorDirectoryAuditCodes.ResourceType,
                    vendorId,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    after,
                    VendorDirectoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            after.Dispose();
        }

        var detail = await VendorDirectoryMapping.LoadDetailAsync(database, vendorId, cancellationToken);
        return detail is null
            ? new VendorCreateResult.ValidationFailed("Created vendor could not be loaded.")
            : new VendorCreateResult.Success(detail);
    }

    public async Task<VendorUpdateResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        VendorUpdateDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var vendor = await LoadTrackedAsync(vendorId, cancellationToken);
        if (vendor is null || !VendorDirectoryAuthorization.CanView(caller, vendor.OwningDepartmentId))
        {
            return new VendorUpdateResult.NotFound();
        }

        if (!VendorDirectoryAuthorization.CanManage(caller, vendor.OwningDepartmentId))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                VendorDirectoryAuditCodes.VendorManageDenied,
                vendorId,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new VendorUpdateResult.Denied();
        }

        if (vendor.IsArchived)
        {
            return new VendorUpdateResult.ValidationFailed(
                "An archived vendor must be restored before it can be updated.");
        }

        if (vendor.RowVersion != document.RowVersion)
        {
            return new VendorUpdateResult.ConcurrencyConflict();
        }

        var changedFields = ComputeHeaderChangedFields(vendor, document);
        if (WillContactsChange(vendor, document.Contacts))
        {
            changedFields.Add("contacts");
        }

        if (WillOfferingsChange(vendor, document.ServiceOfferings))
        {
            changedFields.Add("service_offerings");
        }

        if (WillLinksChange(vendor, document.Links))
        {
            changedFields.Add("links");
        }

        if (changedFields.Count == 0)
        {
            return new VendorUpdateResult.Success(VendorDirectoryMapping.Map(vendor));
        }

        var beforeSnapshot = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(vendor);
        var now = timeProvider.GetUtcNow();
        vendor.ApplyHeader(
            document.DisplayName,
            document.Category,
            document.Description,
            document.Address,
            document.InternalNotes,
            document.Status,
            now);

        if (!TryReconcileContacts(vendor, document.Contacts, now, out var contactError))
        {
            beforeSnapshot.Dispose();
            return new VendorUpdateResult.ValidationFailed(contactError);
        }

        if (!TryReconcileOfferings(vendor, document.ServiceOfferings, now, out var offeringError))
        {
            beforeSnapshot.Dispose();
            return new VendorUpdateResult.ValidationFailed(offeringError);
        }

        if (!TryReconcileLinks(vendor, document.Links, now, out var linkError))
        {
            beforeSnapshot.Dispose();
            return new VendorUpdateResult.ValidationFailed(linkError);
        }

        var afterSnapshot = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(
            vendor,
            VendorDirectoryAuditSnapshots.SortChangedFields(changedFields));
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    VendorDirectoryAuditCodes.ModuleCode,
                    VendorDirectoryAuditCodes.VendorUpdated,
                    VendorDirectoryAuditCodes.ResourceType,
                    vendorId,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    VendorDirectoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new VendorUpdateResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        var detail = await VendorDirectoryMapping.LoadDetailAsync(database, vendorId, cancellationToken);
        return detail is null
            ? new VendorUpdateResult.ValidationFailed("Updated vendor could not be loaded.")
            : new VendorUpdateResult.Success(detail);
    }

    public Task<VendorLifecycleResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            caller,
            vendorId,
            expectedRowVersion,
            VendorDirectoryAuditCodes.VendorArchived,
            (vendor, now) => vendor.TryArchive(caller.EmployeeId, now),
            cancellationToken);

    public Task<VendorLifecycleResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            caller,
            vendorId,
            expectedRowVersion,
            VendorDirectoryAuditCodes.VendorRestored,
            static (vendor, now) => vendor.TryRestore(now),
            cancellationToken);

    private async Task<VendorLifecycleResult> MutateLifecycleAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        Guid expectedRowVersion,
        string actionCode,
        Func<Vendor, DateTimeOffset, bool> mutate,
        CancellationToken cancellationToken)
    {
        var vendor = await LoadTrackedAsync(vendorId, cancellationToken);
        if (vendor is null || !VendorDirectoryAuthorization.CanView(caller, vendor.OwningDepartmentId))
        {
            return new VendorLifecycleResult.NotFound();
        }

        if (!VendorDirectoryAuthorization.CanManage(caller, vendor.OwningDepartmentId))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                VendorDirectoryAuditCodes.VendorManageDenied,
                vendorId,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new VendorLifecycleResult.Denied();
        }

        if (vendor.RowVersion != expectedRowVersion)
        {
            return new VendorLifecycleResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        var beforeSnapshot = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(vendor);
        var changed = mutate(vendor, now);
        if (!changed)
        {
            beforeSnapshot.Dispose();
            var unchanged = VendorDirectoryMapping.Map(vendor);
            return new VendorLifecycleResult.NoOp(unchanged);
        }

        var afterSnapshot = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(vendor);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    VendorDirectoryAuditCodes.ModuleCode,
                    actionCode,
                    VendorDirectoryAuditCodes.ResourceType,
                    vendorId,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    VendorDirectoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new VendorLifecycleResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        var detail = await VendorDirectoryMapping.LoadDetailAsync(database, vendorId, cancellationToken);
        return detail is null
            ? new VendorLifecycleResult.ValidationFailed("Vendor could not be loaded.")
            : new VendorLifecycleResult.Success(detail);
    }

    private async Task AppendDeniedAsync(
        Guid actorEmployeeId,
        string actionCode,
        Guid? resourceId,
        CancellationToken cancellationToken)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                VendorDirectoryAuditCodes.ModuleCode,
                actionCode,
                VendorDirectoryAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
    }

    private Task<Vendor?> LoadTrackedAsync(Guid vendorId, CancellationToken cancellationToken) =>
        database.Vendors
            .AsSplitQuery()
            .Include(vendor => vendor.Contacts)
            .Include(vendor => vendor.ServiceOfferings)
            .Include(vendor => vendor.Links)
            .SingleOrDefaultAsync(vendor => vendor.Id == vendorId, cancellationToken);

    private bool TryReconcileContacts(
        Vendor vendor,
        IReadOnlyList<VendorContactInput> requested,
        DateTimeOffset now,
        out string error)
    {
        error = string.Empty;
        var active = vendor.Contacts.Where(contact => contact.IsActive).ToDictionary(contact => contact.Id);
        var retained = new HashSet<Guid>();
        foreach (var input in requested)
        {
            if (input.Id is null || input.Id == Guid.Empty)
            {
                database.VendorContacts.Add(new VendorContact(
                    Guid.NewGuid(),
                    vendor.Id,
                    input.FullName,
                    input.JobTitle,
                    input.Email,
                    input.PhoneNumber,
                    input.IsPrimary,
                    now));
                continue;
            }

            if (!active.TryGetValue(input.Id.Value, out var current))
            {
                error = "A vendor contact id does not belong to this vendor or is no longer active.";
                return false;
            }

            if (!retained.Add(input.Id.Value))
            {
                error = "A vendor contact cannot be supplied more than once.";
                return false;
            }

            current.Apply(input.FullName, input.JobTitle, input.Email, input.PhoneNumber, input.IsPrimary, now);
        }

        foreach (var contact in active.Values.Where(contact => !retained.Contains(contact.Id)))
        {
            contact.SoftRemove(now);
        }

        return true;
    }

    private bool TryReconcileOfferings(
        Vendor vendor,
        IReadOnlyList<VendorServiceOfferingInput> requested,
        DateTimeOffset now,
        out string error)
    {
        error = string.Empty;
        var active = vendor.ServiceOfferings.Where(offering => offering.IsActive).ToDictionary(offering => offering.Id);
        var retained = new HashSet<Guid>();
        foreach (var input in requested)
        {
            if (input.Id is null || input.Id == Guid.Empty)
            {
                database.VendorServiceOfferings.Add(new VendorServiceOffering(
                    Guid.NewGuid(),
                    vendor.Id,
                    input.ServiceName,
                    input.Description,
                    now));
                continue;
            }

            if (!active.TryGetValue(input.Id.Value, out var current))
            {
                error = "A vendor service offering id does not belong to this vendor or is no longer active.";
                return false;
            }

            if (!retained.Add(input.Id.Value))
            {
                error = "A vendor service offering cannot be supplied more than once.";
                return false;
            }

            current.Apply(input.ServiceName, input.Description);
        }

        foreach (var offering in active.Values.Where(offering => !retained.Contains(offering.Id)))
        {
            offering.SoftRemove(now);
        }

        return true;
    }

    private bool TryReconcileLinks(
        Vendor vendor,
        IReadOnlyList<VendorLinkInput> requested,
        DateTimeOffset now,
        out string error)
    {
        error = string.Empty;
        var active = vendor.Links.Where(link => link.IsActive).ToDictionary(link => link.Id);
        var retained = new HashSet<Guid>();
        foreach (var input in requested)
        {
            if (input.Id is null || input.Id == Guid.Empty)
            {
                database.VendorLinks.Add(new VendorLink(
                    Guid.NewGuid(),
                    vendor.Id,
                    input.LinkType,
                    input.Url,
                    now));
                continue;
            }

            if (!active.TryGetValue(input.Id.Value, out var current))
            {
                error = "A vendor link id does not belong to this vendor or is no longer active.";
                return false;
            }

            if (!retained.Add(input.Id.Value))
            {
                error = "A vendor link cannot be supplied more than once.";
                return false;
            }

            current.Apply(input.LinkType, input.Url);
        }

        foreach (var link in active.Values.Where(link => !retained.Contains(link.Id)))
        {
            link.SoftRemove(now);
        }

        return true;
    }

    private static HashSet<string> ComputeHeaderChangedFields(Vendor vendor, VendorUpdateDocument document)
    {
        var changedFields = new HashSet<string>(StringComparer.Ordinal);
        if (!string.Equals(vendor.DisplayName, document.DisplayName, StringComparison.Ordinal))
        {
            changedFields.Add("display_name");
        }

        if (!string.Equals(vendor.Category, document.Category, StringComparison.Ordinal))
        {
            changedFields.Add("category");
        }

        if (!string.Equals(vendor.Status, document.Status, StringComparison.Ordinal))
        {
            changedFields.Add("status");
        }

        if (!NullableStringEquals(vendor.Description, document.Description))
        {
            changedFields.Add("description");
        }

        if (!NullableStringEquals(vendor.Address, document.Address))
        {
            changedFields.Add("address");
        }

        if (!NullableStringEquals(vendor.InternalNotes, document.InternalNotes))
        {
            changedFields.Add("internal_notes");
        }

        return changedFields;
    }

    private static bool WillContactsChange(Vendor vendor, IReadOnlyList<VendorContactInput> requested)
    {
        var active = vendor.Contacts.Where(contact => contact.IsActive).ToDictionary(contact => contact.Id);
        if (active.Count != requested.Count)
        {
            return true;
        }

        var retained = new HashSet<Guid>();
        foreach (var input in requested)
        {
            if (input.Id is null || input.Id == Guid.Empty || !active.TryGetValue(input.Id.Value, out var current))
            {
                return true;
            }

            retained.Add(input.Id.Value);
            if (!string.Equals(current.FullName, input.FullName, StringComparison.Ordinal) ||
                !NullableStringEquals(current.JobTitle, input.JobTitle) ||
                !NullableStringEquals(current.Email, input.Email) ||
                !NullableStringEquals(current.PhoneNumber, input.PhoneNumber) ||
                current.IsPrimary != input.IsPrimary)
            {
                return true;
            }
        }

        return active.Keys.Any(id => !retained.Contains(id));
    }

    private static bool WillOfferingsChange(Vendor vendor, IReadOnlyList<VendorServiceOfferingInput> requested)
    {
        var active = vendor.ServiceOfferings.Where(offering => offering.IsActive).ToDictionary(offering => offering.Id);
        if (active.Count != requested.Count)
        {
            return true;
        }

        var retained = new HashSet<Guid>();
        foreach (var input in requested)
        {
            if (input.Id is null || input.Id == Guid.Empty || !active.TryGetValue(input.Id.Value, out var current))
            {
                return true;
            }

            retained.Add(input.Id.Value);
            if (!string.Equals(current.ServiceName, input.ServiceName, StringComparison.Ordinal) ||
                !NullableStringEquals(current.Description, input.Description))
            {
                return true;
            }
        }

        return active.Keys.Any(id => !retained.Contains(id));
    }

    private static bool WillLinksChange(Vendor vendor, IReadOnlyList<VendorLinkInput> requested)
    {
        var active = vendor.Links.Where(link => link.IsActive).ToDictionary(link => link.Id);
        if (active.Count != requested.Count)
        {
            return true;
        }

        var retained = new HashSet<Guid>();
        foreach (var input in requested)
        {
            if (input.Id is null || input.Id == Guid.Empty || !active.TryGetValue(input.Id.Value, out var current))
            {
                return true;
            }

            retained.Add(input.Id.Value);
            if (!string.Equals(current.LinkType, input.LinkType, StringComparison.Ordinal) ||
                !string.Equals(current.Url, input.Url, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return active.Keys.Any(id => !retained.Contains(id));
    }

    private static bool NullableStringEquals(string? left, string? right) =>
        string.Equals(left, right, StringComparison.Ordinal);
}
