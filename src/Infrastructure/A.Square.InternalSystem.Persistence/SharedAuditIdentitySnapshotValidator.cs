using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Identity security events (D-028). They carry no before snapshot and, at most, non-sensitive credential state
/// (authentication version, lockout level). Secrets, hashes, tokens and codes can never appear.
/// </summary>
internal static class SharedAuditIdentitySnapshotValidator
{
    private static readonly HashSet<string> AllowedKeys =
        new(IdentityAuditCodes.SnapshotKeys, StringComparer.Ordinal);

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!IdentityAuditCodes.All.Contains(request.ActionCode))
        {
            throw new ArgumentException($"Unsupported Identity audit action '{request.ActionCode}'.", nameof(request));
        }

        var serviceAction = IdentityAuditCodes.ServiceActions.Contains(request.ActionCode);
        if (serviceAction != (request.ActorKind != SharedAuditActorKind.Employee))
        {
            throw new ArgumentException("Worker and machine-client actions must not be attributed to an employee, and vice versa.", nameof(request));
        }

        if (!serviceAction)
        {
            var managedCredentialAction = IdentityAuditCodes.EmployeeManagedCredentialActions.Contains(request.ActionCode);
            var expectedResourceType = managedCredentialAction
                ? IdentityAuditCodes.MachineClientCredentialResourceType
                : IdentityAuditCodes.ResourceType;
            if (!string.Equals(request.ResourceType, expectedResourceType, StringComparison.Ordinal))
            {
                throw new ArgumentException($"{request.ActionCode} must use the {expectedResourceType} resource type.", nameof(request));
            }

            if (managedCredentialAction)
            {
                // Secret Management: the actor is the employee, the resource is the machine-client credential they acted on.
                if (request.ResourceId is null)
                {
                    throw new ArgumentException($"{request.ActionCode} must name the credential it acted on.", nameof(request));
                }
            }
            else if (IdentityAuditCodes.AdministrativeActions.Contains(request.ActionCode))
            {
                // An administrator acts on another employee: the actor is the administrator, the resource the employee.
                if (request.ResourceId is null)
                {
                    throw new ArgumentException($"{request.ActionCode} must name the employee it acted on.", nameof(request));
                }
            }
            else if (request.ResourceId != request.ActorEmployeeId)
            {
                throw new ArgumentException("An Identity audit event's resource is the employee who is also its actor.", nameof(request));
            }
        }
        else
        {
            var expectedResource = request.ActionCode == IdentityAuditCodes.WorkerSecretRotated
                ? IdentityAuditCodes.WorkerResourceType
                : IdentityAuditCodes.MachineClientCredentialResourceType;
            var expectedKind = request.ActionCode == IdentityAuditCodes.WorkerSecretRotated
                ? SharedAuditActorKind.Worker
                : SharedAuditActorKind.MachineClient;
            if (!string.Equals(request.ResourceType, expectedResource, StringComparison.Ordinal)
                || request.ActorKind != expectedKind
                || request.ResourceId is null)
            {
                throw new ArgumentException($"{request.ActionCode} must record a {expectedKind} actor on a {expectedResource}.", nameof(request));
            }

            if (request.ActionCode == IdentityAuditCodes.WorkerSecretRotated && request.ResourceId != request.ActorSubjectId)
            {
                throw new ArgumentException("A worker secret rotation's resource is the worker that rotated it.", nameof(request));
            }
        }

        var administrativeAction = IdentityAuditCodes.AdministrativeActions.Contains(request.ActionCode);
        if (request.Outcome == SharedAuditOutcomes.Denied
            && !administrativeAction
            && !string.Equals(request.ActionCode, IdentityAuditCodes.SignInFailed, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Only a failed sign-in or a refused administrative credential action is recorded as Denied.",
                nameof(request));
        }

        if (request.BeforeSnapshot is not null)
        {
            throw new ArgumentException("Identity audit events carry no before snapshot.", nameof(request));
        }

        if (request.AfterSnapshot is null)
        {
            return;
        }

        if (request.SnapshotSchemaVersion != IdentityAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException("Identity audit snapshot schema version is not supported.", nameof(request));
        }

        var refusedAdministrativeAction = administrativeAction && request.Outcome == SharedAuditOutcomes.Denied;
        foreach (var property in request.AfterSnapshot.RootElement.EnumerateObject())
        {
            // A refused administrative action may say why, from a fixed set of reasons (never free text).
            if (refusedAdministrativeAction
                && string.Equals(property.Name, IdentityAuditCodes.DenialReasonKey, StringComparison.Ordinal)
                && property.Value.ValueKind == JsonValueKind.String
                && IdentityAuditCodes.DenialReasons.Contains(property.Value.GetString()!))
            {
                continue;
            }

            if (!AllowedKeys.Contains(property.Name) || property.Value.ValueKind != JsonValueKind.Number)
            {
                throw new ArgumentException(
                    $"Identity audit snapshot key '{property.Name}' is not allowed.",
                    nameof(request));
            }
        }
    }
}
