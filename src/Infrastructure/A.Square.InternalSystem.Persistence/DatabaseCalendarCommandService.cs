using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseCalendarCommandService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : ICalendarCommandService
{
    public async Task<CalendarCreateResult> CreateAsync(
        Guid callerEmployeeId,
        CalendarCreateDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var caller = await CalendarAuthorizationContextLoader.LoadActiveAsync(
            database,
            callerEmployeeId,
            cancellationToken);
        if (caller is null)
        {
            return new CalendarCreateResult.Denied();
        }

        if (!TryNormalizeCreate(document, out var normalized, out var validationError))
        {
            return new CalendarCreateResult.ValidationFailed(validationError!);
        }

        if (!CalendarAuthorization.CanCreate(
                caller,
                normalized.EntryType,
                normalized.ProjectScope,
                normalized.DepartmentId))
        {
            await RecordCreateDeniedAsync(callerEmployeeId, cancellationToken);
            return new CalendarCreateResult.Denied();
        }

        if (normalized.DepartmentId is Guid departmentId)
        {
            var departmentExists = await database.Departments.AsNoTracking()
                .AnyAsync(department => department.Id == departmentId && department.IsActive, cancellationToken);
            if (!departmentExists)
            {
                return new CalendarCreateResult.ValidationFailed("departmentId must reference an active department.");
            }
        }

        if (normalized.InternalParticipants.Count > 0)
        {
            var participantValidation = await ValidateActiveInternalEmployeesAsync(
                normalized.InternalParticipants.Select(item => item.EmployeeId).ToArray(),
                callerEmployeeId,
                requireCreatorOmitted: true,
                cancellationToken);
            if (participantValidation is not null)
            {
                return new CalendarCreateResult.ValidationFailed(participantValidation);
            }
        }

        var now = timeProvider.GetUtcNow();
        var entryId = Guid.NewGuid();
        var entry = new CalendarEntry(
            entryId,
            normalized.EntryType,
            normalized.Title,
            normalized.Description,
            normalized.ProjectScope,
            normalized.DepartmentId,
            normalized.ClientNameSnapshot,
            normalized.IsAllDay,
            normalized.StartDate,
            normalized.EndDate,
            normalized.StartsAt,
            normalized.EndsAt,
            normalized.TimeZoneId,
            normalized.LocationType,
            normalized.LocationText,
            normalized.OnlineMeetingUrl,
            CalendarEntryStatuses.Scheduled,
            callerEmployeeId,
            cancelledByEmployeeId: null,
            cancelledAt: null,
            archivedByEmployeeId: null,
            archivedAt: null,
            now,
            now,
            Guid.NewGuid());

        database.CalendarEntries.Add(entry);

        var allowParticipants = !string.Equals(
            normalized.EntryType,
            CalendarEntryTypes.Project,
            StringComparison.Ordinal);

        if (allowParticipants)
        {
            database.CalendarEntryParticipants.Add(new CalendarEntryParticipant(
                Guid.NewGuid(),
                entryId,
                callerEmployeeId,
                CalendarParticipantRoles.Organizer,
                callerEmployeeId,
                now));

            foreach (var participant in normalized.InternalParticipants)
            {
                database.CalendarEntryParticipants.Add(new CalendarEntryParticipant(
                    Guid.NewGuid(),
                    entryId,
                    participant.EmployeeId,
                    participant.ParticipantRole,
                    callerEmployeeId,
                    now));
            }

            foreach (var external in normalized.ExternalParticipants)
            {
                database.CalendarExternalParticipants.Add(new CalendarExternalParticipant(
                    Guid.NewGuid(),
                    entryId,
                    external.DisplayName,
                    external.OrganizationName,
                    external.Email,
                    now));
            }
        }

        // Build audit from tracked entities so create + participants + audit share one SaveChanges.
        var trackedInternals = database.ChangeTracker.Entries<CalendarEntryParticipant>()
            .Where(item => item.State == EntityState.Added && item.Entity.CalendarEntryId == entryId)
            .Select(item => item.Entity)
            .ToList();
        var trackedExternals = database.ChangeTracker.Entries<CalendarExternalParticipant>()
            .Where(item => item.State == EntityState.Added && item.Entity.CalendarEntryId == entryId)
            .Select(item => item.Entity)
            .ToList();
        var auditParticipants = CalendarAuditSnapshots.OrderParticipantItems(
            trackedInternals.Select(participant => CalendarAuditSnapshots.InternalItem(
                    participant.Id,
                    participant.ParticipantRole,
                    participant.EmployeeId))
                .Concat(trackedExternals.Select(participant =>
                    CalendarAuditSnapshots.ExternalItem(participant.Id, participant.DisplayName))));

        var afterSnapshot = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry, auditParticipants);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    callerEmployeeId,
                    CalendarAuditCodes.ModuleCode,
                    CalendarAuditCodes.CalendarEntryCreated,
                    CalendarAuditCodes.ResourceType,
                    entryId,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    afterSnapshot,
                    CalendarAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);

            await database.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            afterSnapshot.Dispose();
        }

        var detail = await CalendarEntryMapping.LoadDetailAsync(database, entryId, cancellationToken);
        return detail is null
            ? new CalendarCreateResult.ValidationFailed("Created calendar entry could not be loaded.")
            : new CalendarCreateResult.Success(detail);
    }

    public async Task<CalendarUpdateResult> UpdateAsync(
        Guid callerEmployeeId,
        Guid entryId,
        CalendarPatchDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var access = await LoadManagedVisibleEntryAsync(callerEmployeeId, entryId, cancellationToken);
        if (access.Outcome is not null)
        {
            return access.Outcome switch
            {
                nameof(CalendarUpdateResult.NotFound) => new CalendarUpdateResult.NotFound(),
                nameof(CalendarUpdateResult.Denied) => new CalendarUpdateResult.Denied(),
                _ => new CalendarUpdateResult.Denied(),
            };
        }

        var caller = access.Caller!;
        var entry = access.Entry!;

        if (entry.RowVersion != document.RowVersion)
        {
            return new CalendarUpdateResult.ConcurrencyConflict();
        }

        if (!string.Equals(entry.Status, CalendarEntryStatuses.Scheduled, StringComparison.Ordinal))
        {
            return new CalendarUpdateResult.Conflict("Only Scheduled calendar entries can be patched.");
        }

        if (!document.HasAnyMutableProperty)
        {
            return new CalendarUpdateResult.ValidationFailed("At least one mutable property is required.");
        }

        var beforeSnapshot = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry);
        if (!TryApplyPatch(entry, document, out var changedFields, out var patchError))
        {
            beforeSnapshot.Dispose();
            return new CalendarUpdateResult.ValidationFailed(patchError!);
        }

        if (changedFields.Count == 0)
        {
            beforeSnapshot.Dispose();
            var noOp = await CalendarEntryMapping.ToDetailAsync(database, entry, cancellationToken);
            return new CalendarUpdateResult.NoOp(noOp);
        }

        var now = timeProvider.GetUtcNow();
        entry.UpdatedAt = now;
        var afterSnapshot = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry, changedFields: changedFields);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    CalendarAuditCodes.ModuleCode,
                    CalendarAuditCodes.CalendarEntryUpdated,
                    CalendarAuditCodes.ResourceType,
                    entry.Id,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    CalendarAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);

            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CalendarUpdateResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        var detail = await CalendarEntryMapping.LoadDetailAsync(database, entry.Id, cancellationToken);
        return detail is null
            ? new CalendarUpdateResult.NotFound()
            : new CalendarUpdateResult.Success(detail);
    }

    public Task<CalendarLifecycleResult> CancelAsync(
        Guid callerEmployeeId,
        Guid entryId,
        Guid rowVersion,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            callerEmployeeId,
            entryId,
            rowVersion,
            CalendarEntryStatuses.Cancelled,
            CalendarAuditCodes.CalendarEntryCancelled,
            apply: (entry, now, actorId) =>
            {
                entry.Status = CalendarEntryStatuses.Cancelled;
                entry.CancelledByEmployeeId = actorId;
                entry.CancelledAt = now;
                entry.ArchivedByEmployeeId = null;
                entry.ArchivedAt = null;
                entry.UpdatedAt = now;
            },
            isNoOp: entry =>
                string.Equals(entry.Status, CalendarEntryStatuses.Cancelled, StringComparison.Ordinal),
            validateTransition: entry =>
                string.Equals(entry.Status, CalendarEntryStatuses.Scheduled, StringComparison.Ordinal)
                    ? null
                    : "Only Scheduled calendar entries can be cancelled.",
            cancellationToken);

    public Task<CalendarLifecycleResult> ArchiveAsync(
        Guid callerEmployeeId,
        Guid entryId,
        Guid rowVersion,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            callerEmployeeId,
            entryId,
            rowVersion,
            CalendarEntryStatuses.Archived,
            CalendarAuditCodes.CalendarEntryArchived,
            apply: (entry, now, actorId) =>
            {
                entry.Status = CalendarEntryStatuses.Archived;
                entry.ArchivedByEmployeeId = actorId;
                entry.ArchivedAt = now;
                entry.UpdatedAt = now;
            },
            isNoOp: entry =>
                string.Equals(entry.Status, CalendarEntryStatuses.Archived, StringComparison.Ordinal),
            validateTransition: entry =>
                entry.Status is CalendarEntryStatuses.Scheduled or CalendarEntryStatuses.Cancelled
                    ? null
                    : "Only Scheduled or Cancelled calendar entries can be archived.",
            cancellationToken);

    public Task<CalendarLifecycleResult> RestoreAsync(
        Guid callerEmployeeId,
        Guid entryId,
        Guid rowVersion,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            callerEmployeeId,
            entryId,
            rowVersion,
            targetStatusForNoOp: null,
            CalendarAuditCodes.CalendarEntryRestored,
            apply: (entry, now, _) =>
            {
                if (entry.CancelledByEmployeeId is not null && entry.CancelledAt is not null)
                {
                    entry.Status = CalendarEntryStatuses.Cancelled;
                }
                else
                {
                    entry.Status = CalendarEntryStatuses.Scheduled;
                    entry.CancelledByEmployeeId = null;
                    entry.CancelledAt = null;
                }

                entry.ArchivedByEmployeeId = null;
                entry.ArchivedAt = null;
                entry.UpdatedAt = now;
            },
            isNoOp: _ => false,
            validateTransition: entry =>
                string.Equals(entry.Status, CalendarEntryStatuses.Archived, StringComparison.Ordinal)
                    ? null
                    : "Only Archived calendar entries can be restored.",
            cancellationToken);

    public async Task<CalendarParticipantsPutResult> ReplaceParticipantsAsync(
        Guid callerEmployeeId,
        Guid entryId,
        CalendarParticipantsPutDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var access = await LoadManagedVisibleEntryAsync(callerEmployeeId, entryId, cancellationToken);
        if (access.Outcome is not null)
        {
            return access.Outcome switch
            {
                nameof(CalendarUpdateResult.NotFound) => new CalendarParticipantsPutResult.NotFound(),
                _ => new CalendarParticipantsPutResult.Denied(),
            };
        }

        var entry = access.Entry!;
        if (entry.RowVersion != document.RowVersion)
        {
            return new CalendarParticipantsPutResult.ConcurrencyConflict();
        }

        if (!string.Equals(entry.Status, CalendarEntryStatuses.Scheduled, StringComparison.Ordinal))
        {
            return new CalendarParticipantsPutResult.Conflict("Participants can only be replaced while Scheduled.");
        }

        if (string.Equals(entry.EntryType, CalendarEntryTypes.Project, StringComparison.Ordinal))
        {
            return new CalendarParticipantsPutResult.ValidationFailed("Project entries do not support participants.");
        }

        if (!string.Equals(entry.EntryType, CalendarEntryTypes.ClientMeeting, StringComparison.Ordinal) &&
            document.ExternalParticipants.Count > 0)
        {
            return new CalendarParticipantsPutResult.ValidationFailed(
                "externalParticipants must be an empty array for this entry type.");
        }

        if (document.InternalParticipants.Count > CalendarFieldNormalization.MaxActiveInternalParticipants)
        {
            return new CalendarParticipantsPutResult.ValidationFailed(
                $"internalParticipants must not exceed {CalendarFieldNormalization.MaxActiveInternalParticipants}.");
        }

        if (document.ExternalParticipants.Count > CalendarFieldNormalization.MaxActiveExternalParticipants)
        {
            return new CalendarParticipantsPutResult.ValidationFailed(
                $"externalParticipants must not exceed {CalendarFieldNormalization.MaxActiveExternalParticipants}.");
        }

        var employeeIds = document.InternalParticipants.Select(item => item.EmployeeId).ToArray();
        if (employeeIds.Length != employeeIds.Distinct().Count())
        {
            return new CalendarParticipantsPutResult.ValidationFailed("Duplicate internal participant employeeId values are not allowed.");
        }

        var externalParticipantIds = document.ExternalParticipants
            .Where(item => item.ExternalParticipantId is not null)
            .Select(item => item.ExternalParticipantId!.Value)
            .ToArray();
        if (externalParticipantIds.Length != externalParticipantIds.Distinct().Count())
        {
            return new CalendarParticipantsPutResult.ValidationFailed(
                "Duplicate externalParticipantId values are not allowed.");
        }

        foreach (var item in document.InternalParticipants)
        {
            if (!CalendarParticipantRoles.All.Contains(item.ParticipantRole))
            {
                return new CalendarParticipantsPutResult.ValidationFailed("participantRole must be Organizer or Attendee.");
            }
        }

        if (!document.InternalParticipants.Any(item =>
                string.Equals(item.ParticipantRole, CalendarParticipantRoles.Organizer, StringComparison.Ordinal)))
        {
            return new CalendarParticipantsPutResult.ValidationFailed(
                "Scheduled meeting-like entries require at least one Organizer.");
        }

        var activeEmployeeCheck = await ValidateActiveInternalEmployeesAsync(
            employeeIds,
            creatorEmployeeId: null,
            requireCreatorOmitted: false,
            cancellationToken);
        if (activeEmployeeCheck is not null)
        {
            return new CalendarParticipantsPutResult.ValidationFailed(activeEmployeeCheck);
        }

        var normalizedExternals = new List<(Guid? Id, string DisplayName, string? OrganizationName, string? Email)>();
        var externalKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var external in document.ExternalParticipants)
        {
            if (!CalendarFieldNormalization.TryNormalizeRequiredFreeText(
                    external.DisplayName,
                    CalendarFieldNormalization.ExternalDisplayNameMaxScalars,
                    "displayName",
                    out var displayName,
                    out var displayError))
            {
                return new CalendarParticipantsPutResult.ValidationFailed(displayError!);
            }

            if (!CalendarFieldNormalization.TryNormalizeOptionalFreeText(
                    external.OrganizationName,
                    CalendarFieldNormalization.ExternalOrganizationMaxScalars,
                    "organizationName",
                    out var organizationName,
                    out var orgError))
            {
                return new CalendarParticipantsPutResult.ValidationFailed(orgError!);
            }

            if (!CalendarFieldNormalization.TryNormalizeExternalEmail(
                    external.Email,
                    out var email,
                    out var emailError))
            {
                return new CalendarParticipantsPutResult.ValidationFailed(emailError!);
            }

            var key = $"{displayName}\u001f{organizationName ?? string.Empty}\u001f{email ?? string.Empty}";
            if (!externalKeys.Add(key))
            {
                return new CalendarParticipantsPutResult.ValidationFailed(
                    "Duplicate external participant canonical tuples are not allowed.");
            }

            normalizedExternals.Add((external.ExternalParticipantId, displayName, organizationName, email));
        }

        var now = timeProvider.GetUtcNow();
        var existingInternals = await database.CalendarEntryParticipants
            .Where(participant => participant.CalendarEntryId == entry.Id && participant.RemovedAt == null)
            .ToListAsync(cancellationToken);
        var existingExternals = await database.CalendarExternalParticipants
            .Where(participant => participant.CalendarEntryId == entry.Id && participant.RemovedAt == null)
            .ToListAsync(cancellationToken);

        var beforeParticipants = await CalendarEntryMapping.LoadActiveAuditParticipantsAsync(
            database,
            entry.Id,
            cancellationToken);

        var desiredInternalByEmployee = document.InternalParticipants.ToDictionary(item => item.EmployeeId);
        var mutated = false;

        foreach (var existing in existingInternals)
        {
            if (!desiredInternalByEmployee.TryGetValue(existing.EmployeeId, out var desired))
            {
                existing.RemovedAt = now;
                mutated = true;
                continue;
            }

            if (!string.Equals(existing.ParticipantRole, desired.ParticipantRole, StringComparison.Ordinal))
            {
                existing.RemovedAt = now;
                database.CalendarEntryParticipants.Add(new CalendarEntryParticipant(
                    Guid.NewGuid(),
                    entry.Id,
                    desired.EmployeeId,
                    desired.ParticipantRole,
                    callerEmployeeId,
                    now));
                mutated = true;
            }

            desiredInternalByEmployee.Remove(existing.EmployeeId);
        }

        foreach (var remaining in desiredInternalByEmployee.Values)
        {
            database.CalendarEntryParticipants.Add(new CalendarEntryParticipant(
                Guid.NewGuid(),
                entry.Id,
                remaining.EmployeeId,
                remaining.ParticipantRole,
                callerEmployeeId,
                now));
            mutated = true;
        }

        var desiredExternalById = normalizedExternals
            .Where(item => item.Id is not null)
            .ToDictionary(item => item.Id!.Value);

        foreach (var existing in existingExternals)
        {
            if (!desiredExternalById.TryGetValue(existing.Id, out var desired))
            {
                // May still match a null-id new item with same canonical values — handled below via omit.
                if (normalizedExternals.All(item => item.Id != existing.Id))
                {
                    var stillDesiredUnchanged = normalizedExternals.Any(item =>
                        item.Id is null &&
                        string.Equals(item.DisplayName, existing.DisplayName, StringComparison.Ordinal) &&
                        string.Equals(item.OrganizationName, existing.OrganizationName, StringComparison.Ordinal) &&
                        string.Equals(item.Email, existing.Email, StringComparison.Ordinal));
                    if (!stillDesiredUnchanged)
                    {
                        existing.RemovedAt = now;
                        mutated = true;
                    }
                }

                continue;
            }

            if (!string.Equals(existing.DisplayName, desired.DisplayName, StringComparison.Ordinal) ||
                !string.Equals(existing.OrganizationName, desired.OrganizationName, StringComparison.Ordinal) ||
                !string.Equals(existing.Email, desired.Email, StringComparison.Ordinal))
            {
                existing.RemovedAt = now;
                database.CalendarExternalParticipants.Add(new CalendarExternalParticipant(
                    Guid.NewGuid(),
                    entry.Id,
                    desired.DisplayName,
                    desired.OrganizationName,
                    desired.Email,
                    now));
                mutated = true;
            }

            desiredExternalById.Remove(existing.Id);
        }

        foreach (var desired in desiredExternalById.Values)
        {
            return new CalendarParticipantsPutResult.ValidationFailed(
                "externalParticipantId must reference an active participant on this entry.");
        }

        foreach (var desired in normalizedExternals.Where(item => item.Id is null))
        {
            var matchingExisting = existingExternals.FirstOrDefault(existing =>
                existing.RemovedAt is null &&
                string.Equals(existing.DisplayName, desired.DisplayName, StringComparison.Ordinal) &&
                string.Equals(existing.OrganizationName, desired.OrganizationName, StringComparison.Ordinal) &&
                string.Equals(existing.Email, desired.Email, StringComparison.Ordinal));
            if (matchingExisting is not null)
            {
                continue;
            }

            database.CalendarExternalParticipants.Add(new CalendarExternalParticipant(
                Guid.NewGuid(),
                entry.Id,
                desired.DisplayName,
                desired.OrganizationName,
                desired.Email,
                now));
            mutated = true;
        }

        // Soft-remove actives omitted from the desired set (id-bearing path already handled; catch leftovers).
        var desiredIds = normalizedExternals.Where(item => item.Id is not null).Select(item => item.Id!.Value).ToHashSet();
        var desiredCanonical = normalizedExternals
            .Select(item => $"{item.DisplayName}\u001f{item.OrganizationName ?? string.Empty}\u001f{item.Email ?? string.Empty}")
            .ToHashSet(StringComparer.Ordinal);
        foreach (var existing in existingExternals.Where(item => item.RemovedAt is null))
        {
            var canonical =
                $"{existing.DisplayName}\u001f{existing.OrganizationName ?? string.Empty}\u001f{existing.Email ?? string.Empty}";
            if (!desiredIds.Contains(existing.Id) && !desiredCanonical.Contains(canonical))
            {
                existing.RemovedAt = now;
                mutated = true;
            }
        }

        if (!mutated)
        {
            var noOpDetail = await CalendarEntryMapping.ToDetailAsync(database, entry, cancellationToken);
            return new CalendarParticipantsPutResult.NoOp(noOpDetail);
        }

        entry.UpdatedAt = now;
        var beforeSnapshot = CalendarAuditSnapshots.BuildParticipantsSnapshot(beforeParticipants);
        var afterParticipants = CollectTrackedActiveAuditParticipants(database, entry.Id);
        var afterSnapshot = CalendarAuditSnapshots.BuildParticipantsSnapshot(afterParticipants);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    callerEmployeeId,
                    CalendarAuditCodes.ModuleCode,
                    CalendarAuditCodes.CalendarParticipantsChanged,
                    CalendarAuditCodes.ResourceType,
                    entry.Id,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    CalendarAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CalendarParticipantsPutResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        var detail = await CalendarEntryMapping.LoadDetailAsync(database, entry.Id, cancellationToken);
        return detail is null
            ? new CalendarParticipantsPutResult.NotFound()
            : new CalendarParticipantsPutResult.Success(detail);
    }

    public async Task RecordCreateDeniedAsync(
        Guid actorEmployeeId,
        CancellationToken cancellationToken = default)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                CalendarAuditCodes.ModuleCode,
                CalendarAuditCodes.CalendarEntryCreateDenied,
                CalendarAuditCodes.ResourceType,
                ResourceId: null,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordManageDeniedAsync(
        Guid actorEmployeeId,
        Guid opaqueEntryId,
        CancellationToken cancellationToken = default)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                CalendarAuditCodes.ModuleCode,
                CalendarAuditCodes.CalendarEntryManageDenied,
                CalendarAuditCodes.ResourceType,
                opaqueEntryId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task<CalendarLifecycleResult> MutateLifecycleAsync(
        Guid callerEmployeeId,
        Guid entryId,
        Guid rowVersion,
        string? targetStatusForNoOp,
        string auditAction,
        Action<CalendarEntry, DateTimeOffset, Guid> apply,
        Func<CalendarEntry, bool> isNoOp,
        Func<CalendarEntry, string?> validateTransition,
        CancellationToken cancellationToken)
    {
        var access = await LoadManagedVisibleEntryAsync(callerEmployeeId, entryId, cancellationToken);
        if (access.Outcome is not null)
        {
            return access.Outcome switch
            {
                nameof(CalendarUpdateResult.NotFound) => new CalendarLifecycleResult.NotFound(),
                _ => new CalendarLifecycleResult.Denied(),
            };
        }

        var entry = access.Entry!;
        if (entry.RowVersion != rowVersion)
        {
            return new CalendarLifecycleResult.ConcurrencyConflict();
        }

        if (targetStatusForNoOp is not null &&
            isNoOp(entry) &&
            string.Equals(entry.Status, targetStatusForNoOp, StringComparison.Ordinal))
        {
            var noOpDetail = await CalendarEntryMapping.ToDetailAsync(database, entry, cancellationToken);
            return new CalendarLifecycleResult.NoOp(noOpDetail);
        }

        var transitionError = validateTransition(entry);
        if (transitionError is not null)
        {
            return new CalendarLifecycleResult.Conflict(transitionError);
        }

        var beforeSnapshot = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);
        var now = timeProvider.GetUtcNow();
        apply(entry, now, callerEmployeeId);
        var afterSnapshot = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);

        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    callerEmployeeId,
                    CalendarAuditCodes.ModuleCode,
                    auditAction,
                    CalendarAuditCodes.ResourceType,
                    entry.Id,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    CalendarAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CalendarLifecycleResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        var detail = await CalendarEntryMapping.LoadDetailAsync(database, entry.Id, cancellationToken);
        return detail is null
            ? new CalendarLifecycleResult.NotFound()
            : new CalendarLifecycleResult.Success(detail);
    }

    private async Task<ManagedEntryAccess> LoadManagedVisibleEntryAsync(
        Guid callerEmployeeId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var caller = await CalendarAuthorizationContextLoader.LoadActiveAsync(
            database,
            callerEmployeeId,
            cancellationToken);
        if (caller is null)
        {
            return new ManagedEntryAccess(null, null, nameof(CalendarUpdateResult.Denied));
        }

        var entry = await database.CalendarEntries
            .WhereVisibleTo(caller, database.CalendarEntryParticipants)
            .SingleOrDefaultAsync(item => item.Id == entryId, cancellationToken);
        if (entry is null)
        {
            return new ManagedEntryAccess(caller, null, nameof(CalendarUpdateResult.NotFound));
        }

        if (!CalendarAuthorization.CanManage(
                caller,
                entry.EntryType,
                entry.ProjectScope,
                entry.DepartmentId,
                entry.CreatedByEmployeeId))
        {
            await RecordManageDeniedAsync(callerEmployeeId, entryId, cancellationToken);
            return new ManagedEntryAccess(caller, entry, nameof(CalendarUpdateResult.Denied));
        }

        return new ManagedEntryAccess(caller, entry, null);
    }

    private async Task<string?> ValidateActiveInternalEmployeesAsync(
        IReadOnlyList<Guid> employeeIds,
        Guid? creatorEmployeeId,
        bool requireCreatorOmitted,
        CancellationToken cancellationToken)
    {
        if (requireCreatorOmitted &&
            creatorEmployeeId is Guid creator &&
            employeeIds.Contains(creator))
        {
            return "internalParticipants must not include the creating employee; the server adds the Organizer.";
        }

        if (employeeIds.Count != employeeIds.Distinct().Count())
        {
            return "Duplicate internal participant employeeId values are not allowed.";
        }

        if (employeeIds.Count > CalendarFieldNormalization.MaxCreateOtherInternalParticipants &&
            requireCreatorOmitted)
        {
            return
                $"internalParticipants must not exceed {CalendarFieldNormalization.MaxCreateOtherInternalParticipants} on create.";
        }

        if (employeeIds.Count == 0)
        {
            return null;
        }

        var activeCount = await database.Employees.AsNoTracking()
            .CountAsync(
                employee => employeeIds.Contains(employee.Id) &&
                            employee.EmploymentStatus == EmploymentStatus.Active,
                cancellationToken);
        if (activeCount != employeeIds.Count)
        {
            return "Each internal participant must reference an active employee.";
        }

        return null;
    }

    private static bool TryNormalizeCreate(
        CalendarCreateDocument document,
        out NormalizedCreate normalized,
        out string? error)
    {
        normalized = default!;
        error = null;

        if (!CalendarEntryTypes.All.Contains(document.EntryType))
        {
            error = "entryType is invalid.";
            return false;
        }

        if (!CalendarFieldNormalization.TryNormalizeRequiredFreeText(
                document.Title,
                CalendarFieldNormalization.TitleMaxScalars,
                "title",
                out var title,
                out error))
        {
            return false;
        }

        if (!CalendarFieldNormalization.TryNormalizeOptionalFreeText(
                document.Description,
                CalendarFieldNormalization.DescriptionMaxScalars,
                "description",
                out var description,
                out error))
        {
            return false;
        }

        string? projectScope = null;
        Guid? departmentId = document.DepartmentId;
        string? clientNameSnapshot = null;
        var isAllDay = document.IsAllDay;
        DateOnly? startDate = document.StartDate;
        DateOnly? endDate = document.EndDate;
        DateTimeOffset? startsAt = document.StartsAt;
        DateTimeOffset? endsAt = document.EndsAt;
        string? timeZoneId = document.TimeZoneId;
        var locationType = document.LocationType;
        string? locationText = document.LocationText;
        string? onlineMeetingUrl = document.OnlineMeetingUrl;

        switch (document.EntryType)
        {
            case CalendarEntryTypes.DepartmentMeeting:
                if (departmentId is null || departmentId == Guid.Empty)
                {
                    error = "departmentId is required for DepartmentMeeting.";
                    return false;
                }

                break;

            case CalendarEntryTypes.EventDate:
                departmentId = CalendarKnownIds.EventsDepartmentId;
                break;

            case CalendarEntryTypes.Project:
                if (document.ProjectScope is null ||
                    !CalendarProjectScopes.All.Contains(document.ProjectScope))
                {
                    error = "projectScope is required for Project.";
                    return false;
                }

                projectScope = document.ProjectScope;
                if (string.Equals(projectScope, CalendarProjectScopes.Department, StringComparison.Ordinal))
                {
                    if (departmentId is null || departmentId == Guid.Empty)
                    {
                        error = "departmentId is required for Department-scoped Project.";
                        return false;
                    }
                }
                else if (departmentId is not null)
                {
                    error = "departmentId is forbidden for CompanyWide Project.";
                    return false;
                }

                if (!isAllDay)
                {
                    error = "Project entries must be all-day.";
                    return false;
                }

                if (!string.Equals(locationType, CalendarLocationTypes.Unspecified, StringComparison.Ordinal))
                {
                    error = "Project entries must use locationType Unspecified.";
                    return false;
                }

                startsAt = null;
                endsAt = null;
                timeZoneId = null;
                locationText = null;
                onlineMeetingUrl = null;
                break;

            case CalendarEntryTypes.ClientMeeting:
                if (!CalendarFieldNormalization.TryNormalizeRequiredFreeText(
                        document.ClientNameSnapshot,
                        CalendarFieldNormalization.ClientNameMaxScalars,
                        "clientNameSnapshot",
                        out var clientName,
                        out error))
                {
                    return false;
                }

                clientNameSnapshot = clientName;
                departmentId = null;
                break;

            case CalendarEntryTypes.OnSiteMeeting:
                departmentId = null;
                break;
        }

        if (string.Equals(document.EntryType, CalendarEntryTypes.Project, StringComparison.Ordinal))
        {
            if (startDate is null || endDate is null)
            {
                error = "startDate and endDate are required for Project.";
                return false;
            }

            if (endDate < startDate)
            {
                error = "endDate must be on or after startDate.";
                return false;
            }
        }
        else if (isAllDay)
        {
            if (startDate is null || endDate is null)
            {
                error = "startDate and endDate are required for all-day entries.";
                return false;
            }

            if (endDate < startDate)
            {
                error = "endDate must be on or after startDate.";
                return false;
            }

            if (startsAt is not null || endsAt is not null || timeZoneId is not null)
            {
                error = "Timed fields are forbidden for all-day entries.";
                return false;
            }

            startsAt = null;
            endsAt = null;
            timeZoneId = null;
        }
        else
        {
            if (startsAt is null || endsAt is null)
            {
                error = "startsAt and endsAt are required for timed entries.";
                return false;
            }

            if (endsAt <= startsAt)
            {
                error = "endsAt must be after startsAt.";
                return false;
            }

            if (!CalendarFieldNormalization.TryNormalizeIanaTimeZoneId(timeZoneId, out timeZoneId, out error))
            {
                return false;
            }

            startDate = null;
            endDate = null;
        }

        if (!CalendarLocationTypes.All.Contains(locationType))
        {
            error = "locationType is invalid.";
            return false;
        }

        if (!TryNormalizeLocation(
                locationType,
                locationText,
                onlineMeetingUrl,
                out locationText,
                out onlineMeetingUrl,
                out error))
        {
            return false;
        }

        var internals = new List<CalendarInternalParticipantCreateItem>();
        if (document.InternalParticipants is not null)
        {
            if (string.Equals(document.EntryType, CalendarEntryTypes.Project, StringComparison.Ordinal))
            {
                error = "internalParticipants is forbidden for Project.";
                return false;
            }

            foreach (var item in document.InternalParticipants)
            {
                if (!CalendarParticipantRoles.All.Contains(item.ParticipantRole))
                {
                    error = "participantRole must be Organizer or Attendee.";
                    return false;
                }

                internals.Add(item);
            }
        }

        var externals = new List<CalendarExternalParticipantCreateItem>();
        if (document.ExternalParticipants is not null)
        {
            if (!string.Equals(document.EntryType, CalendarEntryTypes.ClientMeeting, StringComparison.Ordinal))
            {
                error = "externalParticipants is forbidden for this entry type.";
                return false;
            }

            if (document.ExternalParticipants.Count > CalendarFieldNormalization.MaxActiveExternalParticipants)
            {
                error =
                    $"externalParticipants must not exceed {CalendarFieldNormalization.MaxActiveExternalParticipants}.";
                return false;
            }

            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in document.ExternalParticipants)
            {
                if (!CalendarFieldNormalization.TryNormalizeRequiredFreeText(
                        item.DisplayName,
                        CalendarFieldNormalization.ExternalDisplayNameMaxScalars,
                        "displayName",
                        out var displayName,
                        out error))
                {
                    return false;
                }

                if (!CalendarFieldNormalization.TryNormalizeOptionalFreeText(
                        item.OrganizationName,
                        CalendarFieldNormalization.ExternalOrganizationMaxScalars,
                        "organizationName",
                        out var organizationName,
                        out error))
                {
                    return false;
                }

                if (!CalendarFieldNormalization.TryNormalizeExternalEmail(item.Email, out var email, out error))
                {
                    return false;
                }

                var key = $"{displayName}\u001f{organizationName ?? string.Empty}\u001f{email ?? string.Empty}";
                if (!keys.Add(key))
                {
                    error = "Duplicate external participant canonical tuples are not allowed.";
                    return false;
                }

                externals.Add(new CalendarExternalParticipantCreateItem(displayName, organizationName, email));
            }
        }

        normalized = new NormalizedCreate(
            document.EntryType,
            title,
            description,
            projectScope,
            departmentId,
            clientNameSnapshot,
            isAllDay,
            startDate,
            endDate,
            startsAt?.ToUniversalTime(),
            endsAt?.ToUniversalTime(),
            timeZoneId,
            locationType,
            locationText,
            onlineMeetingUrl,
            internals,
            externals);
        return true;
    }

    private static bool TryNormalizeLocation(
        string locationType,
        string? locationTextRaw,
        string? onlineMeetingUrlRaw,
        out string? locationText,
        out string? onlineMeetingUrl,
        out string? error)
    {
        locationText = null;
        onlineMeetingUrl = null;
        error = null;

        switch (locationType)
        {
            case CalendarLocationTypes.Physical:
                if (!CalendarFieldNormalization.TryNormalizeRequiredFreeText(
                        locationTextRaw,
                        CalendarFieldNormalization.LocationTextMaxScalars,
                        "locationText",
                        out var physicalText,
                        out error))
                {
                    return false;
                }

                if (onlineMeetingUrlRaw is not null)
                {
                    error = "onlineMeetingUrl is forbidden for Physical locationType.";
                    return false;
                }

                locationText = physicalText;
                return true;

            case CalendarLocationTypes.Online:
                if (!CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(
                        onlineMeetingUrlRaw,
                        out onlineMeetingUrl,
                        out error) ||
                    onlineMeetingUrl is null)
                {
                    error ??= "onlineMeetingUrl is required for Online locationType.";
                    return false;
                }

                if (locationTextRaw is not null)
                {
                    error = "locationText is forbidden for Online locationType.";
                    return false;
                }

                return true;

            case CalendarLocationTypes.Hybrid:
                if (!CalendarFieldNormalization.TryNormalizeRequiredFreeText(
                        locationTextRaw,
                        CalendarFieldNormalization.LocationTextMaxScalars,
                        "locationText",
                        out var hybridText,
                        out error))
                {
                    return false;
                }

                if (!CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(
                        onlineMeetingUrlRaw,
                        out onlineMeetingUrl,
                        out error) ||
                    onlineMeetingUrl is null)
                {
                    error ??= "onlineMeetingUrl is required for Hybrid locationType.";
                    return false;
                }

                locationText = hybridText;
                return true;

            case CalendarLocationTypes.Unspecified:
                if (locationTextRaw is not null || onlineMeetingUrlRaw is not null)
                {
                    error = "locationText and onlineMeetingUrl are forbidden for Unspecified locationType.";
                    return false;
                }

                return true;

            default:
                error = "locationType is invalid.";
                return false;
        }
    }

    private static bool TryApplyPatch(
        CalendarEntry entry,
        CalendarPatchDocument document,
        out List<string> changedFields,
        out string? error)
    {
        changedFields = [];
        error = null;

        var nextTitle = entry.Title;
        if (document.Title.IsPresent)
        {
            if (document.Title.Kind == OptionalPatchValueKind.Null ||
                !CalendarFieldNormalization.TryNormalizeRequiredFreeText(
                    document.Title.Value,
                    CalendarFieldNormalization.TitleMaxScalars,
                    "title",
                    out nextTitle,
                    out error))
            {
                error ??= "title cannot be null.";
                return false;
            }
        }

        var nextDescription = entry.Description;
        if (document.Description.IsPresent)
        {
            if (!CalendarFieldNormalization.TryNormalizeOptionalFreeText(
                    document.Description.Kind == OptionalPatchValueKind.Null ? null : document.Description.Value,
                    CalendarFieldNormalization.DescriptionMaxScalars,
                    "description",
                    out nextDescription,
                    out error))
            {
                return false;
            }
        }

        var nextClient = entry.ClientNameSnapshot;
        if (document.ClientNameSnapshot.IsPresent)
        {
            if (!string.Equals(entry.EntryType, CalendarEntryTypes.ClientMeeting, StringComparison.Ordinal))
            {
                error = "clientNameSnapshot is not mutable for this entry type.";
                return false;
            }

            if (document.ClientNameSnapshot.Kind == OptionalPatchValueKind.Null ||
                !CalendarFieldNormalization.TryNormalizeRequiredFreeText(
                    document.ClientNameSnapshot.Value,
                    CalendarFieldNormalization.ClientNameMaxScalars,
                    "clientNameSnapshot",
                    out nextClient,
                    out error))
            {
                error ??= "clientNameSnapshot cannot be null.";
                return false;
            }
        }

        var nextIsAllDay = entry.IsAllDay;
        var nextStartDate = entry.StartDate;
        var nextEndDate = entry.EndDate;
        var nextStartsAt = entry.StartsAt;
        var nextEndsAt = entry.EndsAt;
        var nextTimeZoneId = entry.TimeZoneId;
        var nextLocationType = entry.LocationType;
        var nextLocationText = entry.LocationText;
        var nextOnlineUrl = entry.OnlineMeetingUrl;

        if (string.Equals(entry.EntryType, CalendarEntryTypes.Project, StringComparison.Ordinal))
        {
            if (document.IsAllDay.IsPresent ||
                document.StartsAt.IsPresent ||
                document.EndsAt.IsPresent ||
                document.TimeZoneId.IsPresent ||
                document.LocationType.IsPresent ||
                document.LocationText.IsPresent ||
                document.OnlineMeetingUrl.IsPresent)
            {
                error = "Project entries only allow patching title, description, startDate, and endDate.";
                return false;
            }

            if (document.StartDate.IsPresent)
            {
                if (document.StartDate.Kind != OptionalPatchValueKind.Present || document.StartDate.Value is null)
                {
                    error = "startDate cannot be null for Project.";
                    return false;
                }

                nextStartDate = document.StartDate.Value;
            }

            if (document.EndDate.IsPresent)
            {
                if (document.EndDate.Kind != OptionalPatchValueKind.Present || document.EndDate.Value is null)
                {
                    error = "endDate cannot be null for Project.";
                    return false;
                }

                nextEndDate = document.EndDate.Value;
            }

            if (nextEndDate < nextStartDate)
            {
                error = "endDate must be on or after startDate.";
                return false;
            }
        }
        else
        {
            if (document.IsAllDay.IsPresent)
            {
                nextIsAllDay = document.IsAllDay.Value;
            }

            if (nextIsAllDay)
            {
                if (document.IsAllDay.IsPresent && document.IsAllDay.Value)
                {
                    if (document.StartDate.Kind != OptionalPatchValueKind.Present ||
                        document.EndDate.Kind != OptionalPatchValueKind.Present ||
                        document.StartDate.Value is null ||
                        document.EndDate.Value is null)
                    {
                        error = "Switching to all-day requires startDate and endDate.";
                        return false;
                    }

                    if (document.StartsAt.IsPresent || document.EndsAt.IsPresent || document.TimeZoneId.IsPresent)
                    {
                        error = "Timed fields are forbidden when switching to all-day.";
                        return false;
                    }

                    nextStartDate = document.StartDate.Value;
                    nextEndDate = document.EndDate.Value;
                    nextStartsAt = null;
                    nextEndsAt = null;
                    nextTimeZoneId = null;
                }
                else
                {
                    if (document.StartDate.IsPresent)
                    {
                        if (document.StartDate.Kind != OptionalPatchValueKind.Present ||
                            document.StartDate.Value is null)
                        {
                            error = "startDate cannot be null for all-day entries.";
                            return false;
                        }

                        nextStartDate = document.StartDate.Value;
                    }

                    if (document.EndDate.IsPresent)
                    {
                        if (document.EndDate.Kind != OptionalPatchValueKind.Present ||
                            document.EndDate.Value is null)
                        {
                            error = "endDate cannot be null for all-day entries.";
                            return false;
                        }

                        nextEndDate = document.EndDate.Value;
                    }

                    if (document.StartsAt.IsPresent || document.EndsAt.IsPresent || document.TimeZoneId.IsPresent)
                    {
                        error = "Timed fields are forbidden for all-day entries.";
                        return false;
                    }
                }

                if (nextEndDate < nextStartDate)
                {
                    error = "endDate must be on or after startDate.";
                    return false;
                }
            }
            else
            {
                if (document.IsAllDay.IsPresent && !document.IsAllDay.Value)
                {
                    if (document.StartsAt.Kind != OptionalPatchValueKind.Present ||
                        document.EndsAt.Kind != OptionalPatchValueKind.Present ||
                        document.TimeZoneId.Kind != OptionalPatchValueKind.Present ||
                        document.StartsAt.Value is null ||
                        document.EndsAt.Value is null ||
                        document.TimeZoneId.Value is null)
                    {
                        error = "Switching to timed requires startsAt, endsAt, and timeZoneId.";
                        return false;
                    }

                    if (document.StartDate.IsPresent || document.EndDate.IsPresent)
                    {
                        error = "Date fields are forbidden when switching to timed.";
                        return false;
                    }

                    nextStartsAt = document.StartsAt.Value.Value.ToUniversalTime();
                    nextEndsAt = document.EndsAt.Value.Value.ToUniversalTime();
                    if (!CalendarFieldNormalization.TryNormalizeIanaTimeZoneId(
                            document.TimeZoneId.Value,
                            out nextTimeZoneId,
                            out error))
                    {
                        return false;
                    }

                    nextStartDate = null;
                    nextEndDate = null;
                }
                else
                {
                    if (document.StartsAt.IsPresent)
                    {
                        if (document.StartsAt.Kind != OptionalPatchValueKind.Present ||
                            document.StartsAt.Value is null)
                        {
                            error = "startsAt cannot be null for timed entries.";
                            return false;
                        }

                        nextStartsAt = document.StartsAt.Value.Value.ToUniversalTime();
                    }

                    if (document.EndsAt.IsPresent)
                    {
                        if (document.EndsAt.Kind != OptionalPatchValueKind.Present ||
                            document.EndsAt.Value is null)
                        {
                            error = "endsAt cannot be null for timed entries.";
                            return false;
                        }

                        nextEndsAt = document.EndsAt.Value.Value.ToUniversalTime();
                    }

                    if (document.TimeZoneId.IsPresent)
                    {
                        if (document.TimeZoneId.Kind != OptionalPatchValueKind.Present ||
                            !CalendarFieldNormalization.TryNormalizeIanaTimeZoneId(
                                document.TimeZoneId.Value,
                                out nextTimeZoneId,
                                out error))
                        {
                            error ??= "timeZoneId cannot be null for timed entries.";
                            return false;
                        }
                    }

                    if (document.StartDate.IsPresent || document.EndDate.IsPresent)
                    {
                        error = "Date fields are forbidden for timed entries.";
                        return false;
                    }
                }

                if (nextEndsAt <= nextStartsAt)
                {
                    error = "endsAt must be after startsAt.";
                    return false;
                }
            }

            if (document.LocationType.IsPresent)
            {
                if (document.LocationType.Kind != OptionalPatchValueKind.Present ||
                    document.LocationType.Value is null ||
                    !CalendarLocationTypes.All.Contains(document.LocationType.Value))
                {
                    error = "locationType is invalid.";
                    return false;
                }

                nextLocationType = document.LocationType.Value;
            }

            string? patchLocationText = nextLocationText;
            string? patchOnlineUrl = nextOnlineUrl;
            if (document.LocationText.IsPresent)
            {
                patchLocationText = document.LocationText.Kind == OptionalPatchValueKind.Null
                    ? null
                    : document.LocationText.Value;
            }

            if (document.OnlineMeetingUrl.IsPresent)
            {
                patchOnlineUrl = document.OnlineMeetingUrl.Kind == OptionalPatchValueKind.Null
                    ? null
                    : document.OnlineMeetingUrl.Value;
            }

            if (document.LocationType.IsPresent ||
                document.LocationText.IsPresent ||
                document.OnlineMeetingUrl.IsPresent)
            {
                if (!TryNormalizeLocation(
                        nextLocationType,
                        patchLocationText,
                        patchOnlineUrl,
                        out nextLocationText,
                        out nextOnlineUrl,
                        out error))
                {
                    return false;
                }
            }
        }

        var tracked = new List<string>();
        void Track(string code, bool changed)
        {
            if (changed)
            {
                tracked.Add(code);
            }
        }

        Track("title", !string.Equals(nextTitle, entry.Title, StringComparison.Ordinal));
        Track("description", !string.Equals(nextDescription, entry.Description, StringComparison.Ordinal));
        Track("client_name_snapshot", !string.Equals(nextClient, entry.ClientNameSnapshot, StringComparison.Ordinal));
        Track("is_all_day", nextIsAllDay != entry.IsAllDay);
        Track("start_date", nextStartDate != entry.StartDate);
        Track("end_date", nextEndDate != entry.EndDate);
        Track("starts_at", nextStartsAt != entry.StartsAt);
        Track("ends_at", nextEndsAt != entry.EndsAt);
        Track("time_zone_id", !string.Equals(nextTimeZoneId, entry.TimeZoneId, StringComparison.Ordinal));
        Track("location_type", !string.Equals(nextLocationType, entry.LocationType, StringComparison.Ordinal));
        Track("location_text", !string.Equals(nextLocationText, entry.LocationText, StringComparison.Ordinal));
        Track("online_meeting_url", !string.Equals(nextOnlineUrl, entry.OnlineMeetingUrl, StringComparison.Ordinal));

        entry.Title = nextTitle;
        entry.Description = nextDescription;
        entry.ClientNameSnapshot = nextClient;
        entry.IsAllDay = nextIsAllDay;
        entry.StartDate = nextStartDate;
        entry.EndDate = nextEndDate;
        entry.StartsAt = nextStartsAt;
        entry.EndsAt = nextEndsAt;
        entry.TimeZoneId = nextTimeZoneId;
        entry.LocationType = nextLocationType;
        entry.LocationText = nextLocationText;
        entry.OnlineMeetingUrl = nextOnlineUrl;

        changedFields = CalendarAuditSnapshots.SortChangedFields(tracked).ToList();
        return true;
    }

    private sealed record ManagedEntryAccess(
        CurrentEmployeeAuthorizationContext? Caller,
        CalendarEntry? Entry,
        string? Outcome);

    private static IReadOnlyList<CalendarAuditParticipantItem> CollectTrackedActiveAuditParticipants(
        InternalSystemDbContext database,
        Guid entryId)
    {
        var internals = database.ChangeTracker.Entries<CalendarEntryParticipant>()
            .Where(item =>
                item.Entity.CalendarEntryId == entryId &&
                item.Entity.RemovedAt == null &&
                item.State is EntityState.Added or EntityState.Unchanged or EntityState.Modified)
            .Select(item => CalendarAuditSnapshots.InternalItem(
                item.Entity.Id,
                item.Entity.ParticipantRole,
                item.Entity.EmployeeId));

        var externals = database.ChangeTracker.Entries<CalendarExternalParticipant>()
            .Where(item =>
                item.Entity.CalendarEntryId == entryId &&
                item.Entity.RemovedAt == null &&
                item.State is EntityState.Added or EntityState.Unchanged or EntityState.Modified)
            .Select(item => CalendarAuditSnapshots.ExternalItem(
                item.Entity.Id,
                item.Entity.DisplayName));

        return CalendarAuditSnapshots.OrderParticipantItems(internals.Concat(externals));
    }

    private sealed record NormalizedCreate(
        string EntryType,
        string Title,
        string? Description,
        string? ProjectScope,
        Guid? DepartmentId,
        string? ClientNameSnapshot,
        bool IsAllDay,
        DateOnly? StartDate,
        DateOnly? EndDate,
        DateTimeOffset? StartsAt,
        DateTimeOffset? EndsAt,
        string? TimeZoneId,
        string LocationType,
        string? LocationText,
        string? OnlineMeetingUrl,
        IReadOnlyList<CalendarInternalParticipantCreateItem> InternalParticipants,
        IReadOnlyList<CalendarExternalParticipantCreateItem> ExternalParticipants);
}
