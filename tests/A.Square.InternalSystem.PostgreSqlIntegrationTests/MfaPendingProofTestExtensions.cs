using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

internal static class MfaPendingProofTestExtensions
{
    /// <summary>Issues and persists an opaque MFA-login proof, as the credential check does.</summary>
    public static async Task<string> IssueMfaPendingProofAsync(
        this IServiceProvider services,
        Guid employeeId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var proof = await services.GetRequiredService<IMfaPendingProofIssuer>()
            .IssueAsync(employeeId, now, cancellationToken);
        await services.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(cancellationToken);
        return proof;
    }
}
