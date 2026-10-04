using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the Main Website Express BFF machine client for local/development.
/// Credentials must match <c>MACHINE_CLIENT_ID</c> / <c>MACHINE_CLIENT_SECRET</c> in apps/api .env.
/// </summary>
public sealed class IdentityWebsiteBffMachineClientSeeder(
    IInternalSystemDbSession dbContext,
    IMachineClientSecretHasher secretHasher,
    TimeProvider timeProvider)
{
    public const string DefaultClientId = "main-website-api";
    public const string DefaultClientName = "Main Website Express BFF";

    /// <summary>
    /// Development-only shared secret. Must match apps/api <c>MACHINE_CLIENT_SECRET</c>.
    /// </summary>
    public const string DefaultClientSecret =
        "6f0af0164d938bffd2120905c15cd804bf5c5bb579c4e58c011b7db4bf570836da2e54bb2826cdc4d3b17197619e0d9926add1d96cf6fa18227fa04367d8c4cd";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        const string clientId = DefaultClientId;
        const string secret = DefaultClientSecret;

        var existing = await dbContext.Set<MachineClient>()
            .SingleOrDefaultAsync(client => client.ClientId == clientId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var secretHash = secretHasher.Hash(secret);

        if (existing is null)
        {
            var machineClientId = Guid.NewGuid();
            dbContext.Set<MachineClient>().Add(new MachineClient
            {
                Id = machineClientId,
                ClientId = clientId,
                Name = DefaultClientName,
                Status = MachineClientStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
                // The Secret Management "Websites" tab is exactly this seeded client, nothing else (see
                // CreateManagedCredentialHandler, which refuses to create further Website credentials).
                Category = MachineClientCategory.Website,
            });
            dbContext.Set<MachineClientCredential>().Add(new MachineClientCredential
            {
                Id = Guid.NewGuid(),
                MachineClientId = machineClientId,
                SecretHash = secretHash,
                CreatedAt = now,
                VersionNumber = 1,
                SecretPrefix = SecretPrefix(secret),
            });
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        if (existing.Category != MachineClientCategory.Website)
        {
            // Fix-forward for a database seeded before Category was set here: it belongs on the Websites tab.
            existing.Category = MachineClientCategory.Website;
            existing.UpdatedAt = now;
        }

        if (existing.Status != MachineClientStatus.Active)
        {
            existing.Status = MachineClientStatus.Active;
            existing.DisabledAt = null;
            existing.UpdatedAt = now;
        }

        var credentials = await dbContext.Set<MachineClientCredential>()
            .Where(credential => credential.MachineClientId == existing.Id && credential.RevokedAt == null)
            .ToListAsync(cancellationToken);

        if (credentials.Any(credential => credential.SecretHash == secretHash))
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        foreach (var credential in credentials)
        {
            credential.RevokedAt = now;
        }

        var nextVersion = await dbContext.Set<MachineClientCredential>()
            .Where(credential => credential.MachineClientId == existing.Id)
            .Select(credential => (int?)credential.VersionNumber)
            .MaxAsync(cancellationToken) ?? 0;
        dbContext.Set<MachineClientCredential>().Add(new MachineClientCredential
        {
            Id = Guid.NewGuid(),
            MachineClientId = existing.Id,
            SecretHash = secretHash,
            CreatedAt = now,
            VersionNumber = nextVersion + 1,
            SecretPrefix = SecretPrefix(secret),
        });
        existing.UpdatedAt = now;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string SecretPrefix(string secret) => secret[..Math.Min(8, secret.Length)];
}
