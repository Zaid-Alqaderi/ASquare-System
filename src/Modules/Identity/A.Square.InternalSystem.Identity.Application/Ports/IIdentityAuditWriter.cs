namespace A.Square.InternalSystem.Identity.Application.Ports;

/// <summary>
/// One Identity security event. <see cref="EmployeeId"/> is both actor and subject: it is the employee who
/// signed in, failed to sign in, changed a password and so on. Snapshots never carry secrets, only the
/// non-sensitive credential state named here.
/// </summary>
public sealed record IdentityAuditEvent(
    Guid EmployeeId,
    string ActionCode,
    bool Denied,
    long? AuthenticationVersion = null,
    int? LockoutLevel = null);

/// <summary>Writes Identity audit events through the shared audit writer (D-028, D-034).</summary>
public interface IIdentityAuditWriter
{
    Task RecordAsync(IdentityAuditEvent auditEvent, CancellationToken cancellationToken);
}
