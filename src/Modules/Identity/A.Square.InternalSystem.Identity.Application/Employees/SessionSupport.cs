using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Sessions;

namespace A.Square.InternalSystem.Identity.Application;

internal static class RevokeActiveSessions
{
    public static async Task ExecuteAsync(
        IEmployeeSessionStore sessions,
        Guid employeeId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (var session in await sessions.ListActiveByEmployeeIdAsync(employeeId, cancellationToken))
        {
            session.RevokedAt = now;
        }
    }
}

internal static class SessionFactory
{
    public static EmployeeSession Create(
        Guid employeeId,
        long authenticationVersion,
        string refreshHash,
        DateTimeOffset now)
    {
        return new EmployeeSession
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            BoundAuthenticationVersion = authenticationVersion,
            RefreshHash = refreshHash,
            CreatedAt = now,
            ExpiresAt = now.Add(IdentityDurations.Session),
            LastActivityAt = now,
        };
    }
}
