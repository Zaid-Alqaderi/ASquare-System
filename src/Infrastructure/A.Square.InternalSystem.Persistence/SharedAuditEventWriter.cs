using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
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

    public Task AppendAsync(SharedAuditEventAppendRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        ValidateGenericInvariants(request);

        if (string.Equals(request.ModuleCode, ProfilesAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            ValidateProfilesContract(request);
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
