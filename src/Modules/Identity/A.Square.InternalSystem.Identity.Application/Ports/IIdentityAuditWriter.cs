namespace A.Square.InternalSystem.Identity.Application.Ports;

/// <summary>Who performed an Identity operation. Workers and machine clients have no employee (D-028).</summary>
public enum IdentityAuditActor
{
    Employee = 0,
    Worker = 1,
    MachineClient = 2,
}

/// <summary>
/// One Identity security event. For an employee, <see cref="ActorId"/> is both actor and subject: the employee who
/// signed in, failed to sign in, changed a password and so on. The exception is an administrator suspending or
/// restoring another employee's credential, where <see cref="ActorId"/> is the administrator and
/// <see cref="ResourceId"/> the employee acted on. For a worker or machine client it is that service's id.
/// Snapshots never carry secrets, only the non-sensitive credential state named here.
/// </summary>
public sealed record IdentityAuditEvent(
    Guid ActorId,
    string ActionCode,
    bool Denied,
    long? AuthenticationVersion = null,
    int? LockoutLevel = null,
    IdentityAuditActor Actor = IdentityAuditActor.Employee,
    Guid? ResourceId = null,
    string? DenialReason = null);

/// <summary>Writes Identity audit events through the shared audit writer (D-028, D-034).</summary>
public interface IIdentityAuditWriter
{
    Task RecordAsync(IdentityAuditEvent auditEvent, CancellationToken cancellationToken);
}
