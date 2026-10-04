using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Identity security events (sign-in, failed sign-in, lockout, password change, MFA enroll/reset) go to
/// <c>shared_audit_events</c> through <see cref="ISharedAuditEventWriter"/> (D-028, D-034). Like every module's audit
/// path (D-016) it is implemented in central Persistence. The append is staged on the caller's unit of work, so the
/// event commits atomically with the change it records.
/// </summary>
public sealed class DatabaseIdentityAuditWriter(
    ISharedAuditEventWriter sharedAudit,
    TimeProvider timeProvider) : IIdentityAuditWriter
{
    public async Task RecordAsync(IdentityAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);

        JsonDocument? after = null;
        if (auditEvent.AuthenticationVersion is not null
            || auditEvent.LockoutLevel is not null
            || auditEvent.DenialReason is not null)
        {
            var snapshot = new Dictionary<string, object>();
            if (auditEvent.AuthenticationVersion is { } version)
            {
                snapshot["authentication_version"] = version;
            }

            if (auditEvent.LockoutLevel is { } level)
            {
                snapshot["lockout_level"] = level;
            }

            if (auditEvent.DenialReason is { } reason)
            {
                snapshot[IdentityAuditCodes.DenialReasonKey] = reason;
            }

            after = JsonSerializer.SerializeToDocument(snapshot);
        }

        var actorKind = auditEvent.Actor switch
        {
            IdentityAuditActor.Worker => SharedAuditActorKind.Worker,
            IdentityAuditActor.MachineClient => SharedAuditActorKind.MachineClient,
            _ => SharedAuditActorKind.Employee,
        };
        var isEmployee = actorKind == SharedAuditActorKind.Employee;
        // Secret Management: an employee acting on a machine-client credential or a worker's secret still targets
        // that resource's own resource type, even though the actor kind is Employee rather than the resource itself.
        var resourceType = IdentityAuditCodes.EmployeeManagedCredentialActions.Contains(auditEvent.ActionCode)
            ? IdentityAuditCodes.MachineClientCredentialResourceType
            : IdentityAuditCodes.EmployeeManagedWorkerActions.Contains(auditEvent.ActionCode)
                ? IdentityAuditCodes.WorkerResourceType
                : auditEvent.Actor switch
                {
                    IdentityAuditActor.Worker => IdentityAuditCodes.WorkerResourceType,
                    IdentityAuditActor.MachineClient => IdentityAuditCodes.MachineClientCredentialResourceType,
                    _ => IdentityAuditCodes.ResourceType,
                };

        try
        {
            await sharedAudit.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    isEmployee ? auditEvent.ActorId : null,
                    IdentityAuditCodes.ModuleCode,
                    auditEvent.ActionCode,
                    resourceType,
                    auditEvent.ResourceId ?? auditEvent.ActorId,
                    auditEvent.Denied ? SharedAuditOutcomes.Denied : SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    after,
                    after is null ? null : IdentityAuditCodes.SnapshotSchemaVersion,
                    timeProvider.GetUtcNow(),
                    actorKind,
                    isEmployee ? null : auditEvent.ActorId),
                cancellationToken);
        }
        finally
        {
            after?.Dispose();
        }
    }
}
