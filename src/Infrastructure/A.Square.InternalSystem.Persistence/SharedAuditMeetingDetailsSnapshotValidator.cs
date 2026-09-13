using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Meeting Details Shared Audit action-contract validator: resource binding, aggregate non-empty,
/// identity stability, and exact changed_fields pair semantics.
/// </summary>
internal static class SharedAuditMeetingDetailsSnapshotValidator
{
    private static readonly HashSet<string> EligibleEntryTypes =
        new(StringComparer.Ordinal)
        {
            "DepartmentMeeting",
            "ClientMeeting",
            "OnSiteMeeting",
        };

    private static readonly HashSet<string> StateKeys =
        new(StringComparer.Ordinal)
        {
            "calendar_entry_id",
            "meeting_details_id",
            "entry_type",
            "has_summary",
            "has_additional_notes",
            "discussion_point_count",
            "decision_count",
            "action_item_count",
            "recorded_by_employee_id",
        };

    private static readonly HashSet<string> StateWithChangedFieldsKeys =
        new(StateKeys, StringComparer.Ordinal) { "changed_fields" };

    public const int MaxChildCount = 100;

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.ResourceType, MeetingDetailsAuditCodes.ResourceType, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Meeting Details audit events must use the MeetingDetails resource type.",
                nameof(request));
        }

        switch (request.ActionCode)
        {
            case MeetingDetailsAuditCodes.MeetingDetailsCreated:
                ValidateCreated(request);
                break;
            case MeetingDetailsAuditCodes.MeetingDetailsUpdated:
                ValidateUpdated(request);
                break;
            case MeetingDetailsAuditCodes.MeetingDetailsManageDenied:
                ValidateDenied(request);
                break;
            default:
                throw new ArgumentException(
                    $"Unsupported Meeting Details action code '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void EnsureSucceeded(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Meeting Details success actions require Succeeded outcome.", nameof(request));
        }

        if (request.SnapshotSchemaVersion != MeetingDetailsAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException(
                "Meeting Details success actions require snapshot schema version 1.",
                nameof(request));
        }

        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException(
                "Meeting Details success actions require a non-empty resource_id.",
                nameof(request));
        }
    }

    private static void ValidateCreated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
        {
            throw new ArgumentException(
                "MeetingDetailsCreated requires null before and a non-null after snapshot.",
                nameof(request));
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.AfterSnapshot.RootElement,
            StateKeys,
            "MeetingDetailsCreated after");

        var after = ParseState(request.AfterSnapshot.RootElement, "MeetingDetailsCreated after");
        EnsureResourceBinding(after.CalendarEntryId, request.ResourceId!.Value, "MeetingDetailsCreated after");
        if (after.RecordedByEmployeeId != request.ActorEmployeeId)
        {
            throw new ArgumentException(
                "MeetingDetailsCreated after.recorded_by_employee_id must equal actor_employee_id.",
                nameof(request));
        }

        EnsureNonEmptyAggregate(after, "MeetingDetailsCreated after");
    }

    private static void ValidateUpdated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException(
                "MeetingDetailsUpdated requires both before and after snapshots.",
                nameof(request));
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.BeforeSnapshot.RootElement,
            StateKeys,
            "MeetingDetailsUpdated before");
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.AfterSnapshot.RootElement,
            StateWithChangedFieldsKeys,
            "MeetingDetailsUpdated after");

        var before = ParseState(request.BeforeSnapshot.RootElement, "MeetingDetailsUpdated before");
        var after = ParseState(request.AfterSnapshot.RootElement, "MeetingDetailsUpdated after");

        EnsureResourceBinding(before.CalendarEntryId, request.ResourceId!.Value, "MeetingDetailsUpdated before");
        EnsureResourceBinding(after.CalendarEntryId, request.ResourceId.Value, "MeetingDetailsUpdated after");
        EnsureNonEmptyAggregate(before, "MeetingDetailsUpdated before");
        EnsureNonEmptyAggregate(after, "MeetingDetailsUpdated after");

        if (before.CalendarEntryId != after.CalendarEntryId ||
            before.MeetingDetailsId != after.MeetingDetailsId ||
            before.EntryType != after.EntryType ||
            before.RecordedByEmployeeId != after.RecordedByEmployeeId)
        {
            throw new ArgumentException(
                "MeetingDetailsUpdated must keep calendar_entry_id, meeting_details_id, entry_type, and recorded_by_employee_id stable.");
        }

        var requiredChanged = ComputeRequiredChangedFields(before, after);
        var allowedRedactedOnly = new HashSet<string>(StringComparer.Ordinal);
        if (before.HasSummary && after.HasSummary)
        {
            allowedRedactedOnly.Add(MeetingDetailsAuditChangedFields.Summary);
        }

        if (before.HasAdditionalNotes && after.HasAdditionalNotes)
        {
            allowedRedactedOnly.Add(MeetingDetailsAuditChangedFields.AdditionalNotes);
        }

        // Child collections: count changes are observable. Soft-replacement with equal counts is a
        // ratified audit-metadata limitation and cannot be proven from snapshots alone; equal counts
        // therefore do not force discussion_points/decisions/action_items into changed_fields.

        var actualChanged = SharedAuditJsonPrimitives.ReadChangedFields(
            SharedAuditJsonPrimitives.RequireProperty(
                request.AfterSnapshot.RootElement,
                "changed_fields",
                "MeetingDetailsUpdated after"),
            "MeetingDetailsUpdated after.changed_fields",
            MeetingDetailsAuditChangedFields.Allowed);

        if (actualChanged.Count == 0)
        {
            throw new ArgumentException("MeetingDetailsUpdated changed_fields must be non-empty.");
        }

        foreach (var code in requiredChanged)
        {
            if (!actualChanged.Contains(code, StringComparer.Ordinal))
            {
                throw new ArgumentException(
                    "MeetingDetailsUpdated changed_fields is missing an observable metadata difference.");
            }
        }

        foreach (var code in actualChanged)
        {
            if (requiredChanged.Contains(code, StringComparer.Ordinal))
            {
                continue;
            }

            if (allowedRedactedOnly.Contains(code))
            {
                continue;
            }

            if (code == MeetingDetailsAuditChangedFields.DiscussionPoints &&
                (before.DiscussionPointCount > 0 || after.DiscussionPointCount > 0))
            {
                // Equal-count soft-replacement cannot be proven from metadata alone (MD-16).
                continue;
            }

            if (code == MeetingDetailsAuditChangedFields.Decisions &&
                (before.DecisionCount > 0 || after.DecisionCount > 0))
            {
                continue;
            }

            if (code == MeetingDetailsAuditChangedFields.ActionItems &&
                (before.ActionItemCount > 0 || after.ActionItemCount > 0))
            {
                continue;
            }

            throw new ArgumentException(
                "MeetingDetailsUpdated changed_fields contains a code without a corresponding observable change.");
        }
    }

    private static void ValidateDenied(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
        {
            throw new ArgumentException("MeetingDetailsManageDenied requires Denied outcome.", nameof(request));
        }

        if (request.BeforeSnapshot is not null ||
            request.AfterSnapshot is not null ||
            request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException(
                "MeetingDetailsManageDenied requires null snapshots and null schema version.",
                nameof(request));
        }

        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException(
                "MeetingDetailsManageDenied requires an opaque non-empty resource_id.",
                nameof(request));
        }
    }

    private static void EnsureResourceBinding(Guid calendarEntryId, Guid resourceId, string label)
    {
        if (calendarEntryId != resourceId)
        {
            throw new ArgumentException($"{label}.calendar_entry_id must equal the audit resource_id.");
        }
    }

    private static void EnsureNonEmptyAggregate(StateSnapshot state, string label)
    {
        if (!state.HasSummary &&
            !state.HasAdditionalNotes &&
            state.DiscussionPointCount == 0 &&
            state.DecisionCount == 0 &&
            state.ActionItemCount == 0)
        {
            throw new ArgumentException($"{label} must represent a non-empty Meeting Details aggregate.");
        }
    }

    private static List<string> ComputeRequiredChangedFields(StateSnapshot before, StateSnapshot after)
    {
        var changed = new List<string>();
        if (before.HasSummary != after.HasSummary)
        {
            changed.Add(MeetingDetailsAuditChangedFields.Summary);
        }

        if (before.HasAdditionalNotes != after.HasAdditionalNotes)
        {
            changed.Add(MeetingDetailsAuditChangedFields.AdditionalNotes);
        }

        if (before.DiscussionPointCount != after.DiscussionPointCount)
        {
            changed.Add(MeetingDetailsAuditChangedFields.DiscussionPoints);
        }

        if (before.DecisionCount != after.DecisionCount)
        {
            changed.Add(MeetingDetailsAuditChangedFields.Decisions);
        }

        if (before.ActionItemCount != after.ActionItemCount)
        {
            changed.Add(MeetingDetailsAuditChangedFields.ActionItems);
        }

        changed.Sort(StringComparer.Ordinal);
        return changed;
    }

    private static StateSnapshot ParseState(JsonElement root, string label)
    {
        var calendarEntryId = ReadUuid(root, "calendar_entry_id", label);
        var meetingDetailsId = ReadUuid(root, "meeting_details_id", label);
        var entryTypeElement = SharedAuditJsonPrimitives.RequireProperty(root, "entry_type", label);
        SharedAuditJsonPrimitives.EnsureStringAllowlist(entryTypeElement, $"{label}.entry_type", EligibleEntryTypes);
        var entryType = entryTypeElement.GetString()!;

        var hasSummary = ReadBoolean(root, "has_summary", label);
        var hasAdditionalNotes = ReadBoolean(root, "has_additional_notes", label);
        var discussionPointCount = ReadCount(root, "discussion_point_count", label);
        var decisionCount = ReadCount(root, "decision_count", label);
        var actionItemCount = ReadCount(root, "action_item_count", label);
        var recordedBy = ReadUuid(root, "recorded_by_employee_id", label);

        return new StateSnapshot(
            calendarEntryId,
            meetingDetailsId,
            entryType,
            hasSummary,
            hasAdditionalNotes,
            discussionPointCount,
            decisionCount,
            actionItemCount,
            recordedBy);
    }

    private static Guid ReadUuid(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureUuid(element, $"{label}.{name}");
        return Guid.ParseExact(element.GetString()!, "D");
    }

    private static bool ReadBoolean(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureBoolean(element, $"{label}.{name}");
        return element.GetBoolean();
    }

    private static int ReadCount(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureNonNegativeIntInRange(element, $"{label}.{name}", MaxChildCount);
        return element.GetInt32();
    }

    private sealed record StateSnapshot(
        Guid CalendarEntryId,
        Guid MeetingDetailsId,
        string EntryType,
        bool HasSummary,
        bool HasAdditionalNotes,
        int DiscussionPointCount,
        int DecisionCount,
        int ActionItemCount,
        Guid RecordedByEmployeeId);
}
