using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;

/// <summary>
/// The effective lifecycle status shown in the Secret Management UI. Computed at read time from
/// <see cref="MachineClientCredential.RevokedAt"/> and <see cref="MachineClient.ExpiresAt"/> rather than stored, so
/// there is no background job needed to keep it current.
/// </summary>
public static class ManagedCredentialStatuses
{
    public const string Active = "Active";
    public const string Revoked = "Revoked";
    public const string Expired = "Expired";

    public static string ForClient(MachineClient client, int activeCredentialCount, DateTimeOffset now)
    {
        if (client.Status != MachineClientStatus.Active || activeCredentialCount == 0)
        {
            return Revoked;
        }

        return client.ExpiresAt is { } expiresAt && expiresAt <= now ? Expired : Active;
    }

    public static string ForCredential(MachineClient client, MachineClientCredential credential, DateTimeOffset now)
    {
        if (credential.RevokedAt is not null)
        {
            return Revoked;
        }

        return client.ExpiresAt is { } expiresAt && expiresAt <= now ? Expired : Active;
    }
}
