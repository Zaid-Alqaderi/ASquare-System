using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

public sealed class SharedAuditEventWriter(InternalSystemDbContext database) : ISharedAuditEventWriter
{
    private static readonly HashSet<string> ProfilesSnapshotAllowlist =
        new(StringComparer.Ordinal)
        {
            "professional_biography",
            "work_phone",
        };

    private static readonly HashSet<string> CalendarSafeEntryKeys =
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

    private static readonly HashSet<string> CalendarLifecycleKeys =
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

    private static readonly HashSet<string> CalendarParticipantsOnlyKeys =
        new(StringComparer.Ordinal)
        {
            "active_participants",
        };

    private static readonly HashSet<string> MeetingDetailsStateKeys =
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

    public Task AppendAsync(SharedAuditEventAppendRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        ValidateGenericInvariants(request);

        if (string.Equals(request.ModuleCode, ProfilesAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            ValidateProfilesContract(request);
        }
        else if (string.Equals(request.ModuleCode, CalendarAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            ValidateCalendarContract(request);
        }
        else if (string.Equals(request.ModuleCode, MeetingDetailsAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            ValidateMeetingDetailsContract(request);
        }

        var auditEvent = new SharedAuditEvent(
            Guid.NewGuid(),
            request.OccurredAt,
            request.CorrelationId,
            request.ActorEmployeeId,
            request.ModuleCode,
            request.ActionCode,
            request.ResourceType,
            request.ResourceId,
            request.Outcome,
            SerializeSnapshot(request.BeforeSnapshot),
            SerializeSnapshot(request.AfterSnapshot),
            request.SnapshotSchemaVersion);

        database.SharedAuditEvents.Add(auditEvent);
        return Task.CompletedTask;
    }

    private static void ValidateGenericInvariants(SharedAuditEventAppendRequest request)
    {
        if (request.ActorEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An audit actor is required.", nameof(request));
        }

        if (request.CorrelationId == Guid.Empty)
        {
            throw new ArgumentException("A correlation identifier is required.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.ModuleCode) ||
            string.IsNullOrWhiteSpace(request.ActionCode) ||
            string.IsNullOrWhiteSpace(request.ResourceType))
        {
            throw new ArgumentException("Module, action and resource type codes are required.", nameof(request));
        }

        if (request.Outcome is not (SharedAuditOutcomes.Succeeded or SharedAuditOutcomes.Denied))
        {
            throw new ArgumentException("Outcome must be Succeeded or Denied.", nameof(request));
        }

        EnsureJsonObjectOrNull(request.BeforeSnapshot, nameof(request.BeforeSnapshot));
        EnsureJsonObjectOrNull(request.AfterSnapshot, nameof(request.AfterSnapshot));

        var hasSnapshot = request.BeforeSnapshot is not null || request.AfterSnapshot is not null;
        if (!hasSnapshot)
        {
            if (request.SnapshotSchemaVersion is not null)
            {
                throw new ArgumentException(
                    "Snapshot schema version must be null when both snapshots are null.",
                    nameof(request));
            }

            return;
        }

        if (request.SnapshotSchemaVersion is null || request.SnapshotSchemaVersion < 1)
        {
            throw new ArgumentException(
                "Snapshot schema version must be present and at least 1 when a snapshot is provided.",
                nameof(request));
        }
    }

    private static void ValidateProfilesContract(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.ResourceType, ProfilesAuditCodes.ResourceType, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Profiles audit events must use the EmployeeProfile resource type.",
                nameof(request));
        }

        switch (request.ActionCode)
        {
            case ProfilesAuditCodes.ProfileSelfUpdated:
            case ProfilesAuditCodes.ProfileCeoUpdated:
                if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
                {
                    throw new ArgumentException("Profiles success actions require Succeeded outcome.", nameof(request));
                }

                if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
                {
                    throw new ArgumentException(
                        "Profiles success actions require both before and after snapshots.",
                        nameof(request));
                }

                if (request.SnapshotSchemaVersion != ProfilesAuditCodes.SnapshotSchemaVersion)
                {
                    throw new ArgumentException(
                        "Profiles success actions require snapshot schema version 1.",
                        nameof(request));
                }

                EnsureProfilesAllowlistedSnapshot(request.BeforeSnapshot);
                EnsureProfilesAllowlistedSnapshot(request.AfterSnapshot);
                break;

            case ProfilesAuditCodes.ProfileUpdateDenied:
                if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
                {
                    throw new ArgumentException("ProfileUpdateDenied requires Denied outcome.", nameof(request));
                }

                if (request.BeforeSnapshot is not null ||
                    request.AfterSnapshot is not null ||
                    request.SnapshotSchemaVersion is not null)
                {
                    throw new ArgumentException(
                        "ProfileUpdateDenied requires null snapshots and null schema version.",
                        nameof(request));
                }

                break;

            default:
                throw new ArgumentException(
                    $"Unsupported Profiles action code '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void ValidateCalendarContract(SharedAuditEventAppendRequest request)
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
                EnsureCalendarSucceeded(request);
                if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
                {
                    throw new ArgumentException(
                        "CalendarEntryCreated requires null before and a non-null after snapshot.",
                        nameof(request));
                }

                EnsureExactKeySet(
                    request.AfterSnapshot,
                    CalendarSafeEntryKeys.Append("active_participants").ToHashSet(StringComparer.Ordinal),
                    "CalendarEntryCreated after");
                break;

            case CalendarAuditCodes.CalendarEntryUpdated:
                EnsureCalendarSucceeded(request);
                if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
                {
                    throw new ArgumentException(
                        "CalendarEntryUpdated requires both before and after snapshots.",
                        nameof(request));
                }

                EnsureExactKeySet(request.BeforeSnapshot, CalendarSafeEntryKeys, "CalendarEntryUpdated before");
                EnsureExactKeySet(
                    request.AfterSnapshot,
                    CalendarSafeEntryKeys.Append("changed_fields").ToHashSet(StringComparer.Ordinal),
                    "CalendarEntryUpdated after");
                break;

            case CalendarAuditCodes.CalendarEntryCancelled:
            case CalendarAuditCodes.CalendarEntryArchived:
            case CalendarAuditCodes.CalendarEntryRestored:
                EnsureCalendarSucceeded(request);
                if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
                {
                    throw new ArgumentException(
                        $"{request.ActionCode} requires both before and after snapshots.",
                        nameof(request));
                }

                EnsureExactKeySet(request.BeforeSnapshot, CalendarLifecycleKeys, $"{request.ActionCode} before");
                EnsureExactKeySet(request.AfterSnapshot, CalendarLifecycleKeys, $"{request.ActionCode} after");
                break;

            case CalendarAuditCodes.CalendarParticipantsChanged:
                EnsureCalendarSucceeded(request);
                if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
                {
                    throw new ArgumentException(
                        "CalendarParticipantsChanged requires both before and after snapshots.",
                        nameof(request));
                }

                EnsureExactKeySet(
                    request.BeforeSnapshot,
                    CalendarParticipantsOnlyKeys,
                    "CalendarParticipantsChanged before");
                EnsureExactKeySet(
                    request.AfterSnapshot,
                    CalendarParticipantsOnlyKeys,
                    "CalendarParticipantsChanged after");
                break;

            case CalendarAuditCodes.CalendarEntryCreateDenied:
            case CalendarAuditCodes.CalendarEntryManageDenied:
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
                    throw new ArgumentException(
                        "CalendarEntryCreateDenied requires null resource_id.",
                        nameof(request));
                }

                if (request.ActionCode == CalendarAuditCodes.CalendarEntryManageDenied &&
                    request.ResourceId is null)
                {
                    throw new ArgumentException(
                        "CalendarEntryManageDenied requires an opaque resource_id.",
                        nameof(request));
                }

                break;

            default:
                throw new ArgumentException(
                    $"Unsupported Calendar action code '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void ValidateMeetingDetailsContract(SharedAuditEventAppendRequest request)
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
                EnsureMeetingDetailsSucceeded(request);
                if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
                {
                    throw new ArgumentException(
                        "MeetingDetailsCreated requires null before and a non-null after snapshot.",
                        nameof(request));
                }

                EnsureExactKeySet(request.AfterSnapshot, MeetingDetailsStateKeys, "MeetingDetailsCreated after");
                EnsureNoChangedFields(request.AfterSnapshot, "MeetingDetailsCreated after");
                break;

            case MeetingDetailsAuditCodes.MeetingDetailsUpdated:
                EnsureMeetingDetailsSucceeded(request);
                if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
                {
                    throw new ArgumentException(
                        "MeetingDetailsUpdated requires both before and after snapshots.",
                        nameof(request));
                }

                EnsureExactKeySet(request.BeforeSnapshot, MeetingDetailsStateKeys, "MeetingDetailsUpdated before");
                EnsureExactKeySet(
                    request.AfterSnapshot,
                    MeetingDetailsStateKeys.Append("changed_fields").ToHashSet(StringComparer.Ordinal),
                    "MeetingDetailsUpdated after");
                EnsureValidChangedFields(request.AfterSnapshot);
                break;

            case MeetingDetailsAuditCodes.MeetingDetailsManageDenied:
                if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        "MeetingDetailsManageDenied requires Denied outcome.",
                        nameof(request));
                }

                if (request.BeforeSnapshot is not null ||
                    request.AfterSnapshot is not null ||
                    request.SnapshotSchemaVersion is not null)
                {
                    throw new ArgumentException(
                        "MeetingDetailsManageDenied requires null snapshots and null schema version.",
                        nameof(request));
                }

                if (request.ResourceId is null)
                {
                    throw new ArgumentException(
                        "MeetingDetailsManageDenied requires an opaque resource_id.",
                        nameof(request));
                }

                break;

            default:
                throw new ArgumentException(
                    $"Unsupported Meeting Details action code '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void EnsureMeetingDetailsSucceeded(SharedAuditEventAppendRequest request)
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

        if (request.ResourceId is null)
        {
            throw new ArgumentException("Meeting Details success actions require a resource_id.", nameof(request));
        }
    }

    private static void EnsureNoChangedFields(JsonDocument snapshot, string label)
    {
        if (snapshot.RootElement.TryGetProperty("changed_fields", out _))
        {
            throw new ArgumentException($"{label} must not include changed_fields.", nameof(snapshot));
        }
    }

    private static void EnsureValidChangedFields(JsonDocument afterSnapshot)
    {
        if (!afterSnapshot.RootElement.TryGetProperty("changed_fields", out var changedFields) ||
            changedFields.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException("MeetingDetailsUpdated after snapshot requires changed_fields array.");
        }

        var values = changedFields.EnumerateArray()
            .Select(element =>
            {
                if (element.ValueKind != JsonValueKind.String || element.GetString() is not { } value)
                {
                    throw new ArgumentException("changed_fields entries must be strings.");
                }

                return value;
            })
            .ToArray();

        if (values.Length == 0)
        {
            throw new ArgumentException("changed_fields must be non-empty.");
        }

        if (values.Distinct(StringComparer.Ordinal).Count() != values.Length)
        {
            throw new ArgumentException("changed_fields must be unique.");
        }

        var sorted = values.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        if (!values.SequenceEqual(sorted, StringComparer.Ordinal))
        {
            throw new ArgumentException("changed_fields must be ordinally sorted.");
        }

        foreach (var value in values)
        {
            if (!MeetingDetailsAuditChangedFields.Allowed.Contains(value))
            {
                throw new ArgumentException($"changed_fields value '{value}' is not allowed.");
            }
        }
    }

    private static void EnsureCalendarSucceeded(SharedAuditEventAppendRequest request)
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

        if (request.ResourceId is null)
        {
            throw new ArgumentException("Calendar success actions require a resource_id.", nameof(request));
        }
    }

    private static void EnsureExactKeySet(JsonDocument snapshot, HashSet<string> expectedKeys, string label)
    {
        var actual = snapshot.RootElement.EnumerateObject()
            .Select(property => property.Name)
            .ToHashSet(StringComparer.Ordinal);

        if (!actual.SetEquals(expectedKeys))
        {
            var missing = expectedKeys.Except(actual, StringComparer.Ordinal).Order(StringComparer.Ordinal);
            var unexpected = actual.Except(expectedKeys, StringComparer.Ordinal).Order(StringComparer.Ordinal);
            throw new ArgumentException(
                $"{label} snapshot key set mismatch. Missing: [{string.Join(", ", missing)}]; Unexpected: [{string.Join(", ", unexpected)}].");
        }
    }

    private static void EnsureProfilesAllowlistedSnapshot(JsonDocument snapshot)
    {
        foreach (var property in snapshot.RootElement.EnumerateObject())
        {
            if (!ProfilesSnapshotAllowlist.Contains(property.Name))
            {
                throw new ArgumentException(
                    $"Profiles snapshot key '{property.Name}' is not allowlisted.");
            }
        }
    }

    private static void EnsureJsonObjectOrNull(JsonDocument? snapshot, string parameterName)
    {
        if (snapshot is null)
        {
            return;
        }

        if (snapshot.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Audit snapshots must be JSON objects when present.", parameterName);
        }
    }

    private static string? SerializeSnapshot(JsonDocument? snapshot) =>
        snapshot?.RootElement.GetRawText();
}
