using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Meeting Details Shared Audit action-contract validator: resource binding, identity stability, and allowed
/// item kinds. Every successful mutation is an append (MeetingDetailsItemAdded), so there is no before/after
/// diffing to validate - each event just proves which item of which kind was added by which author.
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

    private static readonly HashSet<string> EligibleItemKinds =
        new(StringComparer.Ordinal)
        {
            MeetingDetailsItemKinds.Note,
            MeetingDetailsItemKinds.DiscussionPoint,
            MeetingDetailsItemKinds.Decision,
            MeetingDetailsItemKinds.ActionItem,
        };

    private static readonly HashSet<string> StateKeys =
        new(StringComparer.Ordinal)
        {
            "calendar_entry_id",
            "meeting_details_id",
            "item_id",
            "entry_type",
            "item_kind",
            "author_employee_id",
        };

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
            case MeetingDetailsAuditCodes.MeetingDetailsItemAdded:
                ValidateItemAdded(request);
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

    private static void ValidateItemAdded(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("MeetingDetailsItemAdded requires Succeeded outcome.", nameof(request));
        }

        if (request.SnapshotSchemaVersion != MeetingDetailsAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException(
                "MeetingDetailsItemAdded requires the current snapshot schema version.",
                nameof(request));
        }

        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException(
                "MeetingDetailsItemAdded requires a non-empty resource_id.",
                nameof(request));
        }

        if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
        {
            throw new ArgumentException(
                "MeetingDetailsItemAdded requires a null before and a non-null after snapshot.",
                nameof(request));
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(
            request.AfterSnapshot.RootElement,
            StateKeys,
            "MeetingDetailsItemAdded after");

        var root = request.AfterSnapshot.RootElement;
        var calendarEntryId = ReadUuid(root, "calendar_entry_id", "MeetingDetailsItemAdded after");
        ReadUuid(root, "meeting_details_id", "MeetingDetailsItemAdded after");
        ReadUuid(root, "item_id", "MeetingDetailsItemAdded after");

        var entryTypeElement = SharedAuditJsonPrimitives.RequireProperty(root, "entry_type", "MeetingDetailsItemAdded after");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            entryTypeElement,
            "MeetingDetailsItemAdded after.entry_type",
            EligibleEntryTypes);

        var itemKindElement = SharedAuditJsonPrimitives.RequireProperty(root, "item_kind", "MeetingDetailsItemAdded after");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            itemKindElement,
            "MeetingDetailsItemAdded after.item_kind",
            EligibleItemKinds);

        var authorEmployeeId = ReadUuid(root, "author_employee_id", "MeetingDetailsItemAdded after");

        if (calendarEntryId != request.ResourceId.Value)
        {
            throw new ArgumentException("MeetingDetailsItemAdded after.calendar_entry_id must equal the audit resource_id.");
        }

        if (authorEmployeeId != request.ActorEmployeeId)
        {
            throw new ArgumentException(
                "MeetingDetailsItemAdded after.author_employee_id must equal actor_employee_id.",
                nameof(request));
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

    private static Guid ReadUuid(JsonElement root, string name, string label)
    {
        var element = SharedAuditJsonPrimitives.RequireProperty(root, name, label);
        SharedAuditJsonPrimitives.EnsureUuid(element, $"{label}.{name}");
        return Guid.ParseExact(element.GetString()!, "D");
    }
}
