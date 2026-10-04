using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Calendar Shared Audit action-contract validator: per-snapshot shape, cross-field relations,
/// before/after pair semantics, and action-specific lifecycle/participant transitions.
/// </summary>
internal static class SharedAuditCalendarSnapshotValidator
{
    private static readonly char[] CanonicalEdgeTrimChars = [' ', '\t', '\n', '\r'];
    private static readonly Guid EventsDepartmentId = WellKnownDepartmentIds.Events;

    private static readonly HashSet<string> EntryTypes = new(CalendarEntryTypes.All, StringComparer.Ordinal);
    private static readonly HashSet<string> Statuses = new(CalendarEntryStatuses.All, StringComparer.Ordinal);
    private static readonly HashSet<string> LocationTypes = new(CalendarLocationTypes.All, StringComparer.Ordinal);
    private static readonly HashSet<string> ProjectScopes = new(CalendarProjectScopes.All, StringComparer.Ordinal);
    private static readonly HashSet<string> ParticipantRoles = new(CalendarParticipantRoles.All, StringComparer.Ordinal);
    private static readonly HashSet<string> ChangedFieldCodes =
        new(CalendarAuditSnapshots.ChangedFieldCodes, StringComparer.Ordinal);

    private static readonly HashSet<string> SafeEntryKeys =
        new(StringComparer.Ordinal)
        {
            "entry_type",
            "title",
            "project_scope",
            "department_id",
            "client_name_snapshot",
            "is_all_day",
            "start_date",
            "end_date",
            "starts_at",
            "ends_at",
            "time_zone_id",
            "location_type",
            "status",
            "created_by_employee_id",
            "cancelled_by_employee_id",
            "cancelled_at",
            "archived_by_employee_id",
            "archived_at",
            "has_description",
            "has_location_text",
            "has_online_meeting_url",
        };

    private static readonly HashSet<string> SafeEntryCreatedKeys =
        new(SafeEntryKeys, StringComparer.Ordinal) { "active_participants" };

    private static readonly HashSet<string> SafeEntryUpdatedAfterKeys =
        new(SafeEntryKeys, StringComparer.Ordinal) { "changed_fields" };

    private static readonly HashSet<string> LifecycleKeys =
        new(StringComparer.Ordinal)
        {
            "entry_type",
            "title",
            "status",
            "created_by_employee_id",
            "cancelled_by_employee_id",
            "cancelled_at",
            "archived_by_employee_id",
            "archived_at",
            "has_description",
            "has_location_text",
            "has_online_meeting_url",
        };

    private static readonly HashSet<string> ParticipantsOnlyKeys =
        new(StringComparer.Ordinal) { "active_participants" };

    private static readonly HashSet<string> InternalParticipantKeys =
        new(StringComparer.Ordinal) { "participant_id", "kind", "participant_role" };

    private static readonly HashSet<string> ExternalParticipantKeys =
        new(StringComparer.Ordinal) { "participant_id", "kind" };

    public const int MaxInternalParticipants = 200;
    public const int MaxExternalParticipants = 100;

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.ResourceType, CalendarAuditCodes.ResourceType, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Calendar audit events must use the CalendarEntry resource type.",
                nameof(request));
        }

        switch (request.ActionCode)
        {
            case CalendarAuditCodes.CalendarEntryCreated:
                ValidateCreated(request);
                break;
            case CalendarAuditCodes.CalendarEntryUpdated:
                ValidateUpdated(request);
                break;
            case CalendarAuditCodes.CalendarEntryCancelled:
                ValidateCancelled(request);
                break;
            case CalendarAuditCodes.CalendarEntryArchived:
                ValidateArchived(request);
                break;
            case CalendarAuditCodes.CalendarEntryRestored:
                ValidateRestored(request);
                break;
            case CalendarAuditCodes.CalendarParticipantsChanged:
                ValidateParticipantsChanged(request);
                break;
            case CalendarAuditCodes.CalendarEntryCreateDenied:
            case CalendarAuditCodes.CalendarEntryManageDenied:
                ValidateDenied(request);
                break;
            default:
                throw new ArgumentException(
                    $"Unsupported Calendar action code '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void EnsureSucceeded(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Calendar success actions require Succeeded outcome.", nameof(request));
        }

        if (request.SnapshotSchemaVersion != CalendarAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException(
                "Calendar success actions require snapshot schema version 1.",
                nameof(request));
        }

        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("Calendar success actions require a non-empty resource_id.", nameof(request));
        }
    }

    private static void ValidateCreated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
        {
            throw new ArgumentException(
                "CalendarEntryCreated requires null before and a non-null after snapshot.",
                nameof(request));
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.AfterSnapshot.RootElement,
            SafeEntryCreatedKeys,
            "CalendarEntryCreated after");

        var after = ParseSafeEntry(request.AfterSnapshot.RootElement, "CalendarEntryCreated after", requireParticipants: true);
        if (after.CreatedByEmployeeId != request.ActorEmployeeId)
        {
            throw new ArgumentException(
                "CalendarEntryCreated after.created_by_employee_id must equal actor_employee_id.",
                nameof(request));
        }

        if (after.Status != CalendarEntryStatuses.Scheduled ||
            after.CancelledByEmployeeId is not null ||
            after.CancelledAt is not null ||
            after.ArchivedByEmployeeId is not null ||
            after.ArchivedAt is not null)
        {
            throw new ArgumentException("CalendarEntryCreated after must represent initial Scheduled lifecycle state.");
        }

        if (after.EntryType == CalendarEntryTypes.Project)
        {
            if (after.Participants.Count != 0)
            {
                throw new ArgumentException("Project create audit must have an empty active_participants array.");
            }
        }
        else if (!after.Participants.Any(p =>
                     p.Kind == CalendarAuditParticipantKinds.Internal &&
                     p.ParticipantRole == CalendarParticipantRoles.Organizer))
        {
            throw new ArgumentException(
                "Non-Project create audit must include the auto-Organizer in active_participants.");
        }

        if (after.EntryType != CalendarEntryTypes.ClientMeeting &&
            after.Participants.Any(p => p.Kind == CalendarAuditParticipantKinds.External))
        {
            throw new ArgumentException(
                "Only ClientMeeting create audit may include External participants.");
        }
    }

    private static void ValidateUpdated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException(
                "CalendarEntryUpdated requires both before and after snapshots.",
                nameof(request));
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.BeforeSnapshot.RootElement,
            SafeEntryKeys,
            "CalendarEntryUpdated before");
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.AfterSnapshot.RootElement,
            SafeEntryUpdatedAfterKeys,
            "CalendarEntryUpdated after");

        var before = ParseSafeEntry(request.BeforeSnapshot.RootElement, "CalendarEntryUpdated before", requireParticipants: false);
        var after = ParseSafeEntry(request.AfterSnapshot.RootElement, "CalendarEntryUpdated after", requireParticipants: false);

        EnsureImmutableIdentityStable(before, after, "CalendarEntryUpdated");

        if (before.Status != CalendarEntryStatuses.Scheduled)
        {
            throw new ArgumentException("CalendarEntryUpdated before must be Scheduled.");
        }

        if (before.Status != after.Status ||
            before.CancelledByEmployeeId != after.CancelledByEmployeeId ||
            before.CancelledAt != after.CancelledAt ||
            before.ArchivedByEmployeeId != after.ArchivedByEmployeeId ||
            before.ArchivedAt != after.ArchivedAt)
        {
            throw new ArgumentException(
                "CalendarEntryUpdated must not change lifecycle status or attribution fields.");
        }

        var requiredChanged = ComputeRequiredUpdateChangedFields(before, after);
        var allowedRedactedOnly = new HashSet<string>(StringComparer.Ordinal);
        if (before.HasDescription && after.HasDescription)
        {
            allowedRedactedOnly.Add("description");
        }

        if (before.HasLocationText && after.HasLocationText)
        {
            allowedRedactedOnly.Add("location_text");
        }

        if (before.HasOnlineMeetingUrl && after.HasOnlineMeetingUrl)
        {
            allowedRedactedOnly.Add("online_meeting_url");
        }

        var actualChanged = SharedAuditJsonPrimitives.ReadChangedFields(
            SharedAuditJsonPrimitives.RequireProperty(
                request.AfterSnapshot.RootElement,
                "changed_fields",
                "CalendarEntryUpdated after"),
            "CalendarEntryUpdated after.changed_fields",
            ChangedFieldCodes);

        if (actualChanged.Count == 0)
        {
            throw new ArgumentException("CalendarEntryUpdated changed_fields must be non-empty.");
        }

        foreach (var code in requiredChanged)
        {
            if (!actualChanged.Contains(code, StringComparer.Ordinal))
            {
                throw new ArgumentException(
                    "CalendarEntryUpdated changed_fields is missing an observable metadata difference.");
            }
        }

        foreach (var code in actualChanged)
        {
            if (requiredChanged.Contains(code, StringComparer.Ordinal))
            {
                continue;
            }

            // D-009: redacted-only edits are audited via changed_fields even when has_* flags are unchanged.
            // Raw text is absent from snapshots, so those extras cannot be re-derived beyond this allowance.
            if (!allowedRedactedOnly.Contains(code))
            {
                throw new ArgumentException(
                    "CalendarEntryUpdated changed_fields contains a code without a corresponding observable change.");
            }
        }

        if (requiredChanged.Count == 0 &&
            !actualChanged.Any(code => allowedRedactedOnly.Contains(code)))
        {
            throw new ArgumentException("CalendarEntryUpdated rejects identical before/after metadata (no-op).");
        }
    }

    private static void ValidateCancelled(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        var (before, after) = ParseLifecyclePair(request, CalendarAuditCodes.CalendarEntryCancelled);
        EnsureLifecycleStableCore(before, after, CalendarAuditCodes.CalendarEntryCancelled);

        if (before.Status != CalendarEntryStatuses.Scheduled ||
            before.CancelledByEmployeeId is not null ||
            before.CancelledAt is not null ||
            before.ArchivedByEmployeeId is not null ||
            before.ArchivedAt is not null)
        {
            throw new ArgumentException("CalendarEntryCancelled before must be Scheduled with null attribution.");
        }

        if (after.CancelledByEmployeeId != request.ActorEmployeeId)
        {
            throw new ArgumentException(
                "CalendarEntryCancelled after.cancelled_by_employee_id must equal actor_employee_id.",
                nameof(request));
        }

        if (after.Status != CalendarEntryStatuses.Cancelled ||
            after.CancelledAt is null ||
            after.ArchivedByEmployeeId is not null ||
            after.ArchivedAt is not null)
        {
            throw new ArgumentException("CalendarEntryCancelled after must be Cancelled with cancel attribution only.");
        }
    }

    private static void ValidateArchived(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        var (before, after) = ParseLifecyclePair(request, CalendarAuditCodes.CalendarEntryArchived);
        EnsureLifecycleStableCore(before, after, CalendarAuditCodes.CalendarEntryArchived);

        if (before.ArchivedByEmployeeId is not null || before.ArchivedAt is not null)
        {
            throw new ArgumentException("CalendarEntryArchived before must not already be archived.");
        }

        if (before.Status == CalendarEntryStatuses.Scheduled)
        {
            if (before.CancelledByEmployeeId is not null || before.CancelledAt is not null)
            {
                throw new ArgumentException("Scheduled before-state cannot carry cancel attribution.");
            }
        }
        else if (before.Status == CalendarEntryStatuses.Cancelled)
        {
            if (before.CancelledByEmployeeId is null || before.CancelledAt is null)
            {
                throw new ArgumentException("Cancelled before-state requires cancel attribution.");
            }
        }
        else
        {
            throw new ArgumentException("CalendarEntryArchived before must be Scheduled or Cancelled.");
        }

        if (after.ArchivedByEmployeeId != request.ActorEmployeeId)
        {
            throw new ArgumentException(
                "CalendarEntryArchived after.archived_by_employee_id must equal actor_employee_id.",
                nameof(request));
        }

        if (after.Status != CalendarEntryStatuses.Archived ||
            after.ArchivedAt is null)
        {
            throw new ArgumentException("CalendarEntryArchived after must be Archived with archive attribution.");
        }

        if (after.CancelledByEmployeeId != before.CancelledByEmployeeId ||
            after.CancelledAt != before.CancelledAt)
        {
            throw new ArgumentException("CalendarEntryArchived must preserve cancel attribution from before.");
        }
    }

    private static void ValidateRestored(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        var (before, after) = ParseLifecyclePair(request, CalendarAuditCodes.CalendarEntryRestored);
        EnsureLifecycleStableCore(before, after, CalendarAuditCodes.CalendarEntryRestored);

        if (before.Status != CalendarEntryStatuses.Archived ||
            before.ArchivedByEmployeeId is null ||
            before.ArchivedAt is null)
        {
            throw new ArgumentException("CalendarEntryRestored before must be Archived with archive attribution.");
        }

        if (after.ArchivedByEmployeeId is not null || after.ArchivedAt is not null)
        {
            throw new ArgumentException("CalendarEntryRestored after must clear archive attribution.");
        }

        var hadCancel = before.CancelledByEmployeeId is not null || before.CancelledAt is not null;
        if (hadCancel)
        {
            if (before.CancelledByEmployeeId is null || before.CancelledAt is null)
            {
                throw new ArgumentException("Cancel attribution must be wholly present or wholly absent.");
            }

            if (after.Status != CalendarEntryStatuses.Cancelled ||
                after.CancelledByEmployeeId != before.CancelledByEmployeeId ||
                after.CancelledAt != before.CancelledAt)
            {
                throw new ArgumentException(
                    "Restore with retained cancel attribution must yield Cancelled with the same cancel pair.");
            }
        }
        else if (after.Status != CalendarEntryStatuses.Scheduled ||
                 after.CancelledByEmployeeId is not null ||
                 after.CancelledAt is not null)
        {
            throw new ArgumentException(
                "Restore without cancel attribution must yield Scheduled with null cancel pair.");
        }
    }

    private static void ValidateParticipantsChanged(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException(
                "CalendarParticipantsChanged requires both before and after snapshots.",
                nameof(request));
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.BeforeSnapshot.RootElement,
            ParticipantsOnlyKeys,
            "CalendarParticipantsChanged before");
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.AfterSnapshot.RootElement,
            ParticipantsOnlyKeys,
            "CalendarParticipantsChanged after");

        var before = ParseParticipants(
            SharedAuditJsonPrimitives.RequireProperty(
                request.BeforeSnapshot.RootElement,
                "active_participants",
                "CalendarParticipantsChanged before"),
            "CalendarParticipantsChanged before.active_participants");
        var after = ParseParticipants(
            SharedAuditJsonPrimitives.RequireProperty(
                request.AfterSnapshot.RootElement,
                "active_participants",
                "CalendarParticipantsChanged after"),
            "CalendarParticipantsChanged after.active_participants");

        if (ParticipantSetsEqual(before, after))
        {
            throw new ArgumentException(
                "CalendarParticipantsChanged requires a real participant-set or role change.");
        }
    }

    private static void ValidateDenied(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
        {
            throw new ArgumentException($"{request.ActionCode} requires Denied outcome.", nameof(request));
        }

        if (request.BeforeSnapshot is not null ||
            request.AfterSnapshot is not null ||
            request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException(
                $"{request.ActionCode} requires null snapshots and null schema version.",
                nameof(request));
        }

        if (request.ActionCode == CalendarAuditCodes.CalendarEntryCreateDenied &&
            request.ResourceId is not null)
        {
            throw new ArgumentException("CalendarEntryCreateDenied requires null resource_id.", nameof(request));
        }

        if (request.ActionCode == CalendarAuditCodes.CalendarEntryManageDenied &&
            (request.ResourceId is null || request.ResourceId == Guid.Empty))
        {
            throw new ArgumentException(
                "CalendarEntryManageDenied requires an opaque non-empty resource_id.",
                nameof(request));
        }
    }

    private static (LifecycleSnapshot Before, LifecycleSnapshot After) ParseLifecyclePair(
        SharedAuditEventAppendRequest request,
        string action)
    {
        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException($"{action} requires both before and after snapshots.", nameof(request));
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.BeforeSnapshot.RootElement,
            LifecycleKeys,
            $"{action} before");
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.AfterSnapshot.RootElement,
            LifecycleKeys,
            $"{action} after");

        return (
            ParseLifecycle(request.BeforeSnapshot.RootElement, $"{action} before"),
            ParseLifecycle(request.AfterSnapshot.RootElement, $"{action} after"));
    }

    private static void EnsureLifecycleStableCore(
        LifecycleSnapshot before,
        LifecycleSnapshot after,
        string action)
    {
        if (before.EntryType != after.EntryType ||
            before.Title != after.Title ||
            before.CreatedByEmployeeId != after.CreatedByEmployeeId ||
            before.HasDescription != after.HasDescription ||
            before.HasLocationText != after.HasLocationText ||
            before.HasOnlineMeetingUrl != after.HasOnlineMeetingUrl)
        {
            throw new ArgumentException($"{action} must not change non-lifecycle metadata fields.");
        }
    }

    private static void EnsureImmutableIdentityStable(SafeEntrySnapshot before, SafeEntrySnapshot after, string action)
    {
        if (before.EntryType != after.EntryType ||
            before.ProjectScope != after.ProjectScope ||
            before.DepartmentId != after.DepartmentId ||
            before.CreatedByEmployeeId != after.CreatedByEmployeeId)
        {
            throw new ArgumentException(
                $"{action} must keep entry_type, project_scope, department_id, and created_by_employee_id stable.");
        }
    }

    private static List<string> ComputeRequiredUpdateChangedFields(SafeEntrySnapshot before, SafeEntrySnapshot after)
    {
        var changed = new List<string>();
        if (before.Title != after.Title)
        {
            changed.Add("title");
        }

        if (before.HasDescription != after.HasDescription)
        {
            changed.Add("description");
        }

        if (before.ClientNameSnapshot != after.ClientNameSnapshot)
        {
            changed.Add("client_name_snapshot");
        }

        if (before.IsAllDay != after.IsAllDay)
        {
            changed.Add("is_all_day");
        }

        if (before.StartDate != after.StartDate)
        {
            changed.Add("start_date");
        }

        if (before.EndDate != after.EndDate)
        {
            changed.Add("end_date");
        }

        if (before.StartsAt != after.StartsAt)
        {
            changed.Add("starts_at");
        }

        if (before.EndsAt != after.EndsAt)
        {
            changed.Add("ends_at");
        }

        if (before.TimeZoneId != after.TimeZoneId)
        {
            changed.Add("time_zone_id");
        }

        if (before.LocationType != after.LocationType)
        {
            changed.Add("location_type");
        }

        if (before.HasLocationText != after.HasLocationText)
        {
            changed.Add("location_text");
        }

        if (before.HasOnlineMeetingUrl != after.HasOnlineMeetingUrl)
        {
            changed.Add("online_meeting_url");
        }

        changed.Sort(StringComparer.Ordinal);
        return changed;
    }

    private static SafeEntrySnapshot ParseSafeEntry(JsonElement root, string label, bool requireParticipants)
    {
        var entryType = ReadAllowlistedString(root, "entry_type", label, EntryTypes);
        var title = ReadCanonicalNonEmptyString(root, "title", label, maxScalars: 200);
        var projectScope = ReadNullableAllowlistedString(root, "project_scope", label, ProjectScopes);
        var departmentId = ReadNullableUuid(root, "department_id", label);
        var clientName = ReadNullableCanonicalString(root, "client_name_snapshot", label, maxScalars: 200);
        var isAllDay = ReadBoolean(root, "is_all_day", label);
        var startDate = ReadNullableDate(root, "start_date", label);
        var endDate = ReadNullableDate(root, "end_date", label);
        var startsAt = ReadNullableInstant(root, "starts_at", label);
        var endsAt = ReadNullableInstant(root, "ends_at", label);
        var timeZoneId = ReadNullableTimeZone(root, "time_zone_id", label);
        var locationType = ReadAllowlistedString(root, "location_type", label, LocationTypes);
        var status = ReadAllowlistedString(root, "status", label, Statuses);
        var createdBy = ReadUuid(root, "created_by_employee_id", label);
        var cancelledBy = ReadNullableUuid(root, "cancelled_by_employee_id", label);
        var cancelledAt = ReadNullableInstant(root, "cancelled_at", label);
        var archivedBy = ReadNullableUuid(root, "archived_by_employee_id", label);
        var archivedAt = ReadNullableInstant(root, "archived_at", label);
        var hasDescription = ReadBoolean(root, "has_description", label);
        var hasLocationText = ReadBoolean(root, "has_location_text", label);
        var hasOnlineMeetingUrl = ReadBoolean(root, "has_online_meeting_url", label);

        EnsureProjectAndTypeShape(
            entryType,
            projectScope,
            departmentId,
            clientName,
            isAllDay,
            startDate,
            endDate,
            startsAt,
            endsAt,
            timeZoneId,
            locationType,
            hasLocationText,
            hasOnlineMeetingUrl,
            label);

        EnsureAllDayXorTimed(isAllDay, startDate, endDate, startsAt, endsAt, timeZoneId, entryType, label);
        EnsureDateAndTimeOrder(startDate, endDate, startsAt, endsAt, label);
        EnsureLocationPresence(locationType, hasLocationText, hasOnlineMeetingUrl, label);
        EnsureStatusAttribution(status, cancelledBy, cancelledAt, archivedBy, archivedAt, label);

        IReadOnlyList<ParticipantItem> participants = Array.Empty<ParticipantItem>();
        if (requireParticipants)
        {
            participants = ParseParticipants(
                SharedAuditJsonPrimitives.RequireProperty(root, "active_participants", label),
                $"{label}.active_participants");

            if (entryType == CalendarEntryTypes.Project && participants.Count != 0)
            {
                throw new ArgumentException($"{label} Project active_participants must be empty.");
            }
        }

        return new SafeEntrySnapshot(
            entryType,
            title,
            projectScope,
            departmentId,
            clientName,
            isAllDay,
            startDate,
            endDate,
            startsAt,
            endsAt,
            timeZoneId,
            locationType,
            status,
            createdBy,
            cancelledBy,
            cancelledAt,
            archivedBy,
            archivedAt,
            hasDescription,
            hasLocationText,
            hasOnlineMeetingUrl,
            participants);
    }

    private static LifecycleSnapshot ParseLifecycle(JsonElement root, string label)
    {
        var entryType = ReadAllowlistedString(root, "entry_type", label, EntryTypes);
        var title = ReadCanonicalNonEmptyString(root, "title", label, maxScalars: 200);
        var status = ReadAllowlistedString(root, "status", label, Statuses);
        var createdBy = ReadUuid(root, "created_by_employee_id", label);
        var cancelledBy = ReadNullableUuid(root, "cancelled_by_employee_id", label);
        var cancelledAt = ReadNullableInstant(root, "cancelled_at", label);
        var archivedBy = ReadNullableUuid(root, "archived_by_employee_id", label);
        var archivedAt = ReadNullableInstant(root, "archived_at", label);
        var hasDescription = ReadBoolean(root, "has_description", label);
        var hasLocationText = ReadBoolean(root, "has_location_text", label);
        var hasOnlineMeetingUrl = ReadBoolean(root, "has_online_meeting_url", label);
        EnsureStatusAttribution(status, cancelledBy, cancelledAt, archivedBy, archivedAt, label);

        return new LifecycleSnapshot(
            entryType,
            title,
            status,
            createdBy,
            cancelledBy,
            cancelledAt,
            archivedBy,
            archivedAt,
            hasDescription,
            hasLocationText,
            hasOnlineMeetingUrl);
    }

    private static void EnsureProjectAndTypeShape(
        string entryType,
        string? projectScope,
        Guid? departmentId,
        string? clientName,
        bool isAllDay,
        DateOnly? startDate,
        DateOnly? endDate,
        DateTimeOffset? startsAt,
        DateTimeOffset? endsAt,
        string? timeZoneId,
        string locationType,
        bool hasLocationText,
        bool hasOnlineMeetingUrl,
        string label)
    {
        if (entryType == CalendarEntryTypes.Project)
        {
            if (projectScope is null)
            {
                throw new ArgumentException($"{label} Project requires project_scope.");
            }

            if (projectScope == CalendarProjectScopes.Department && departmentId is null)
            {
                throw new ArgumentException($"{label} Department Project requires department_id.");
            }

            if (projectScope == CalendarProjectScopes.CompanyWide && departmentId is not null)
            {
                throw new ArgumentException($"{label} CompanyWide Project forbids department_id.");
            }

            if (!isAllDay ||
                startDate is null ||
                endDate is null ||
                startsAt is not null ||
                endsAt is not null ||
                timeZoneId is not null ||
                locationType != CalendarLocationTypes.Unspecified ||
                hasLocationText ||
                hasOnlineMeetingUrl ||
                clientName is not null)
            {
                throw new ArgumentException($"{label} Project violates forced all-day Unspecified shape.");
            }

            return;
        }

        if (projectScope is not null)
        {
            throw new ArgumentException($"{label} non-Project entries forbid project_scope.");
        }

        switch (entryType)
        {
            case CalendarEntryTypes.DepartmentMeeting:
                if (departmentId is null)
                {
                    throw new ArgumentException($"{label} DepartmentMeeting requires department_id.");
                }

                if (clientName is not null)
                {
                    throw new ArgumentException($"{label} DepartmentMeeting forbids client_name_snapshot.");
                }

                break;

            case CalendarEntryTypes.EventDate:
                if (departmentId != EventsDepartmentId)
                {
                    throw new ArgumentException($"{label} EventDate requires the Events department_id.");
                }

                if (clientName is not null)
                {
                    throw new ArgumentException($"{label} EventDate forbids client_name_snapshot.");
                }

                break;

            case CalendarEntryTypes.ClientMeeting:
                if (departmentId is not null)
                {
                    throw new ArgumentException($"{label} ClientMeeting forbids department_id.");
                }

                if (clientName is null)
                {
                    throw new ArgumentException($"{label} ClientMeeting requires client_name_snapshot.");
                }

                break;

            case CalendarEntryTypes.OnSiteMeeting:
                if (departmentId is not null)
                {
                    throw new ArgumentException($"{label} OnSiteMeeting forbids department_id.");
                }

                if (clientName is not null)
                {
                    throw new ArgumentException($"{label} OnSiteMeeting forbids client_name_snapshot.");
                }

                break;
        }
    }

    private static void EnsureAllDayXorTimed(
        bool isAllDay,
        DateOnly? startDate,
        DateOnly? endDate,
        DateTimeOffset? startsAt,
        DateTimeOffset? endsAt,
        string? timeZoneId,
        string entryType,
        string label)
    {
        if (isAllDay)
        {
            if (startDate is null ||
                endDate is null ||
                startsAt is not null ||
                endsAt is not null ||
                timeZoneId is not null)
            {
                throw new ArgumentException($"{label} all-day entries require dates and forbid instants/time_zone_id.");
            }
        }
        else
        {
            if (entryType == CalendarEntryTypes.Project)
            {
                throw new ArgumentException($"{label} Project cannot be timed.");
            }

            if (startDate is not null ||
                endDate is not null ||
                startsAt is null ||
                endsAt is null ||
                timeZoneId is null)
            {
                throw new ArgumentException($"{label} timed entries require instants/time_zone_id and forbid dates.");
            }
        }
    }

    private static void EnsureDateAndTimeOrder(
        DateOnly? startDate,
        DateOnly? endDate,
        DateTimeOffset? startsAt,
        DateTimeOffset? endsAt,
        string label)
    {
        if (startDate is not null && endDate is not null && endDate < startDate)
        {
            throw new ArgumentException($"{label} end_date must be on or after start_date.");
        }

        if (startsAt is not null && endsAt is not null && endsAt <= startsAt)
        {
            throw new ArgumentException($"{label} ends_at must be after starts_at.");
        }
    }

    private static void EnsureLocationPresence(
        string locationType,
        bool hasLocationText,
        bool hasOnlineMeetingUrl,
        string label)
    {
        switch (locationType)
        {
            case CalendarLocationTypes.Physical:
                if (!hasLocationText || hasOnlineMeetingUrl)
                {
                    throw new ArgumentException($"{label} Physical requires has_location_text and forbids has_online_meeting_url.");
                }

                break;
            case CalendarLocationTypes.Online:
                if (hasLocationText || !hasOnlineMeetingUrl)
                {
                    throw new ArgumentException($"{label} Online requires has_online_meeting_url and forbids has_location_text.");
                }

                break;
            case CalendarLocationTypes.Hybrid:
                if (!hasLocationText || !hasOnlineMeetingUrl)
                {
                    throw new ArgumentException($"{label} Hybrid requires both location presence flags.");
                }

                break;
            case CalendarLocationTypes.Unspecified:
                if (hasLocationText || hasOnlineMeetingUrl)
                {
                    throw new ArgumentException($"{label} Unspecified forbids both location presence flags.");
                }

                break;
        }
    }

    private static void EnsureStatusAttribution(
        string status,
        Guid? cancelledBy,
        DateTimeOffset? cancelledAt,
        Guid? archivedBy,
        DateTimeOffset? archivedAt,
        string label)
    {
        var cancelPresent = cancelledBy is not null || cancelledAt is not null;
        var cancelComplete = cancelledBy is not null && cancelledAt is not null;
        var archivePresent = archivedBy is not null || archivedAt is not null;
        var archiveComplete = archivedBy is not null && archivedAt is not null;

        if (cancelPresent != cancelComplete)
        {
            throw new ArgumentException($"{label} cancel attribution must be wholly null or wholly non-null.");
        }

        if (archivePresent != archiveComplete)
        {
            throw new ArgumentException($"{label} archive attribution must be wholly null or wholly non-null.");
        }

        if (cancelledAt is not null && archivedAt is not null && archivedAt < cancelledAt)
        {
            throw new ArgumentException($"{label} archived_at must not precede cancelled_at.");
        }

        switch (status)
        {
            case CalendarEntryStatuses.Scheduled:
                if (cancelComplete || archiveComplete)
                {
                    throw new ArgumentException($"{label} Scheduled forbids cancel/archive attribution.");
                }

                break;
            case CalendarEntryStatuses.Cancelled:
                if (!cancelComplete || archiveComplete)
                {
                    throw new ArgumentException($"{label} Cancelled requires cancel attribution and forbids archive attribution.");
                }

                break;
            case CalendarEntryStatuses.Archived:
                if (!archiveComplete)
                {
                    throw new ArgumentException($"{label} Archived requires archive attribution.");
                }

                break;
        }
    }

    private static IReadOnlyList<ParticipantItem> ParseParticipants(JsonElement element, string fieldLabel)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException($"{fieldLabel} must be a JSON array.");
        }

        var items = new List<ParticipantItem>();
        var seenIds = new HashSet<Guid>();
        var internalCount = 0;
        var externalCount = 0;
        var sawExternal = false;

        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException($"{fieldLabel} entries must be JSON objects.");
            }

            if (!item.TryGetProperty("kind", out var kindElement) || kindElement.ValueKind != JsonValueKind.String)
            {
                throw new ArgumentException($"{fieldLabel} entry kind must be a string.");
            }

            var kind = kindElement.GetString();
            if (kind is null ||
                (kind != CalendarAuditParticipantKinds.Internal &&
                 kind != CalendarAuditParticipantKinds.External))
            {
                throw new ArgumentException($"{fieldLabel} entry kind is not allowlisted.");
            }

            if (kind == CalendarAuditParticipantKinds.Internal)
            {
                if (sawExternal)
                {
                    // Deterministic order representable without employee/display sort keys:
                    // all Internal before External; within Internal, Organizer before Attendee.
                    throw new ArgumentException($"{fieldLabel} must list Internal participants before External.");
                }

                SharedAuditJsonPrimitives.EnsureExactObjectKeys(item, InternalParticipantKeys, $"{fieldLabel} internal entry");
                var participantId = ReadUuidProperty(item, "participant_id", fieldLabel);
                var role = ReadAllowlistedString(item, "participant_role", fieldLabel, ParticipantRoles);
                if (items.Count > 0 &&
                    items[^1].Kind == CalendarAuditParticipantKinds.Internal &&
                    items[^1].ParticipantRole == CalendarParticipantRoles.Attendee &&
                    role == CalendarParticipantRoles.Organizer)
                {
                    throw new ArgumentException($"{fieldLabel} must list Organizer before Attendee.");
                }

                items.Add(new ParticipantItem(participantId, kind, role));
                internalCount++;
            }
            else
            {
                sawExternal = true;
                SharedAuditJsonPrimitives.EnsureExactObjectKeys(item, ExternalParticipantKeys, $"{fieldLabel} external entry");
                var participantId = ReadUuidProperty(item, "participant_id", fieldLabel);
                items.Add(new ParticipantItem(participantId, kind, null));
                externalCount++;
            }

            if (!seenIds.Add(items[^1].ParticipantId))
            {
                throw new ArgumentException($"{fieldLabel} contains duplicate participant_id values.");
            }
        }

        // employeeId/displayName sort keys are intentionally absent from audit metadata; full
        // within-role ordering cannot be re-derived from the ratified participant audit schema.

        if (internalCount > MaxInternalParticipants)
        {
            throw new ArgumentException($"{fieldLabel} exceeds the maximum of {MaxInternalParticipants} internal participants.");
        }

        if (externalCount > MaxExternalParticipants)
        {
            throw new ArgumentException($"{fieldLabel} exceeds the maximum of {MaxExternalParticipants} external participants.");
        }

        return items;
    }

    private static bool ParticipantSetsEqual(IReadOnlyList<ParticipantItem> left, IReadOnlyList<ParticipantItem> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (left[i].ParticipantId != right[i].ParticipantId ||
                left[i].Kind != right[i].Kind ||
                left[i].ParticipantRole != right[i].ParticipantRole)
            {
                return false;
            }
        }

        return true;
    }

    private static string ReadAllowlistedString(
        JsonElement root,
        string name,
        string label,
        HashSet<string> allowed)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureStringAllowlist(element, $"{label}.{name}", allowed);
        return element.GetString()!;
    }

    private static string? ReadNullableAllowlistedString(
        JsonElement root,
        string name,
        string label,
        HashSet<string> allowed)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureNullableStringAllowlist(element, $"{label}.{name}", allowed);
        return element.ValueKind == JsonValueKind.Null ? null : element.GetString();
    }

    private static string ReadCanonicalNonEmptyString(JsonElement root, string name, string label, int maxScalars)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureNonNullString(element, $"{label}.{name}", maxScalars);
        var value = element.GetString()!;
        if (!string.Equals(value, value.Trim(CanonicalEdgeTrimChars), StringComparison.Ordinal))
        {
            throw new ArgumentException($"{label}.{name} must already be in stored canonical form.");
        }

        if (!CalendarFieldNormalization.HasMeaningfulContent(value))
        {
            throw new ArgumentException($"{label}.{name} must contain meaningful content.");
        }

        return value;
    }

    private static string? ReadNullableCanonicalString(JsonElement root, string name, string label, int maxScalars)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        SharedAuditJsonPrimitives.EnsureNonNullString(element, $"{label}.{name}", maxScalars);
        var value = element.GetString()!;
        if (!string.Equals(value, value.Trim(CanonicalEdgeTrimChars), StringComparison.Ordinal))
        {
            throw new ArgumentException($"{label}.{name} must already be in stored canonical form.");
        }

        if (!CalendarFieldNormalization.HasMeaningfulContent(value))
        {
            throw new ArgumentException($"{label}.{name} must contain meaningful content when provided.");
        }

        return value;
    }

    private static string? ReadNullableTimeZone(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        SharedAuditJsonPrimitives.EnsureNonNullString(element, $"{label}.{name}", maxUnicodeScalars: 64);
        var value = element.GetString()!;
        if (!string.Equals(value, value.Trim(CanonicalEdgeTrimChars), StringComparison.Ordinal))
        {
            throw new ArgumentException($"{label}.{name} must already be in stored canonical form.");
        }

        if (!CalendarFieldNormalization.TryNormalizeIanaTimeZoneId(value, out var normalized, out _) ||
            !string.Equals(value, normalized, StringComparison.Ordinal))
        {
            throw new ArgumentException($"{label}.{name} must be a recognized canonical IANA time zone id.");
        }

        return value;
    }

    private static bool ReadBoolean(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureBoolean(element, $"{label}.{name}");
        return element.GetBoolean();
    }

    private static Guid ReadUuid(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureUuid(element, $"{label}.{name}");
        return Guid.ParseExact(element.GetString()!, "D");
    }

    private static Guid? ReadNullableUuid(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureNullableUuid(element, $"{label}.{name}");
        return element.ValueKind == JsonValueKind.Null ? null : Guid.ParseExact(element.GetString()!, "D");
    }

    private static Guid ReadUuidProperty(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureUuid(element, $"{label}.{name}");
        return Guid.ParseExact(element.GetString()!, "D");
    }

    private static DateOnly? ReadNullableDate(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureNullableDate(element, $"{label}.{name}");
        return element.ValueKind == JsonValueKind.Null
            ? null
            : DateOnly.ParseExact(element.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static DateTimeOffset? ReadNullableInstant(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureNullableUtcInstant(element, $"{label}.{name}");
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return DateTimeOffset.ParseExact(
            element.GetString()!,
            "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
    }

    private sealed record SafeEntrySnapshot(
        string EntryType,
        string Title,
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
        string Status,
        Guid CreatedByEmployeeId,
        Guid? CancelledByEmployeeId,
        DateTimeOffset? CancelledAt,
        Guid? ArchivedByEmployeeId,
        DateTimeOffset? ArchivedAt,
        bool HasDescription,
        bool HasLocationText,
        bool HasOnlineMeetingUrl,
        IReadOnlyList<ParticipantItem> Participants);

    private sealed record LifecycleSnapshot(
        string EntryType,
        string Title,
        string Status,
        Guid CreatedByEmployeeId,
        Guid? CancelledByEmployeeId,
        DateTimeOffset? CancelledAt,
        Guid? ArchivedByEmployeeId,
        DateTimeOffset? ArchivedAt,
        bool HasDescription,
        bool HasLocationText,
        bool HasOnlineMeetingUrl);

    private sealed record ParticipantItem(Guid ParticipantId, string Kind, string? ParticipantRole);
}
