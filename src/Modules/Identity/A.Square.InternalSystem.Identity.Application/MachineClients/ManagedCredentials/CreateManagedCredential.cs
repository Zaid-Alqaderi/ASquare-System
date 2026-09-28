using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;

/// <summary>Secret Management: creates a new API Key / Internal-Worker / Website credential and its first version.</summary>
public sealed record CreateManagedCredentialCommand(
    MachineClientCategory Category,
    string Name,
    string? Description,
    string? Consumer,
    string? Notes,
    DateTimeOffset? ExpiresAt,
    Guid CreatedByEmployeeId);

/// <summary>The one moment the plaintext secret exists outside the hash: it is not stored or logged again.</summary>
public sealed record CreateManagedCredentialResult(Guid MachineClientId, string ClientId, Guid CredentialId, string Secret);

public interface ICreateManagedCredential
{
    Task<IdentityResult<CreateManagedCredentialResult>> ExecuteAsync(
        CreateManagedCredentialCommand command,
        CancellationToken cancellationToken);
}

public sealed class CreateManagedCredentialHandler(
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IMachineClientStore machineClients,
    IMachineClientSecretHasher hasher,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : ICreateManagedCredential
{
    private const int NameMaxLength = 200;
    private const int DescriptionMaxLength = 1000;
    private const int ConsumerMaxLength = 200;
    private const int NotesMaxLength = 4000;

    public async Task<IdentityResult<CreateManagedCredentialResult>> ExecuteAsync(
        CreateManagedCredentialCommand command,
        CancellationToken cancellationToken)
    {
        // Internal / Workers is the fixed set discovered from infrastructure/cloudflare (see WorkerCredentialMapper)
        // and Website is just the one seeded Main Website BFF client (IdentityWebsiteBffMachineClientSeeder) — neither
        // tab creates new identities from this UI, only API Keys does.
        if (command.Category is MachineClientCategory.InternalWorker or MachineClientCategory.Website)
        {
            return IdentityResult<CreateManagedCredentialResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                $"{command.Category} credentials are a fixed set and cannot be created here.");
        }

        var name = command.Name?.Trim() ?? string.Empty;
        if (name.Length == 0 || name.Length > NameMaxLength)
        {
            return IdentityResult<CreateManagedCredentialResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                $"Name is required and must be at most {NameMaxLength} characters.");
        }

        if (command.Description?.Length > DescriptionMaxLength
            || command.Consumer?.Length > ConsumerMaxLength
            || command.Notes?.Length > NotesMaxLength)
        {
            return IdentityResult<CreateManagedCredentialResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "One or more fields exceed their maximum length.");
        }

        if (command.CreatedByEmployeeId == Guid.Empty)
        {
            return IdentityResult<CreateManagedCredentialResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "Authentication is required.");
        }

        var now = timeProvider.GetUtcNow();
        var client = new MachineClient
        {
            Id = Guid.NewGuid(),
            ClientId = GenerateClientId(command.Category, name),
            Name = name,
            Status = MachineClientStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
            Category = command.Category,
            Description = NormalizeOptional(command.Description),
            Consumer = NormalizeOptional(command.Consumer),
            Notes = NormalizeOptional(command.Notes),
            ExpiresAt = command.ExpiresAt,
            CreatedByEmployeeId = command.CreatedByEmployeeId,
        };
        await machineClients.AddAsync(client, cancellationToken);

        var secret = tokens.Generate();
        var credential = new MachineClientCredential
        {
            Id = Guid.NewGuid(),
            MachineClientId = client.Id,
            SecretHash = hasher.Hash(secret),
            CreatedAt = now,
            VersionNumber = 1,
            SecretPrefix = SecretPrefix(secret),
        };
        await machineClients.AddCredentialAsync(credential, cancellationToken);

        await audit.RecordAsync(
            new IdentityAuditEvent(
                command.CreatedByEmployeeId,
                IdentityAuditCodes.MachineClientCredentialCreated,
                Denied: false,
                Actor: IdentityAuditActor.Employee,
                ResourceId: credential.Id),
            cancellationToken);
        await audit.RecordAsync(
            new IdentityAuditEvent(
                command.CreatedByEmployeeId,
                IdentityAuditCodes.MachineClientCredentialRevealed,
                Denied: false,
                Actor: IdentityAuditActor.Employee,
                ResourceId: credential.Id),
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<CreateManagedCredentialResult>.Success(
            new CreateManagedCredentialResult(client.Id, client.ClientId, credential.Id, secret));
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string SecretPrefix(string secret) => secret[..Math.Min(8, secret.Length)];

    /// <summary>
    /// A readable, unique client id: a category prefix, a short slug of the name, and a random suffix so two
    /// credentials with the same name never collide (ClientId is unique — <c>ux_identity_machine_clients_client_id</c>).
    /// </summary>
    private static string GenerateClientId(MachineClientCategory category, string name)
    {
        var prefix = category switch
        {
            MachineClientCategory.ApiKey => "apikey",
            MachineClientCategory.InternalWorker => "worker",
            MachineClientCategory.Website => "website",
            _ => "client",
        };
        var slug = Slugify(name);
        var suffix = Convert.ToHexString(Guid.NewGuid().ToByteArray())[..8].ToLowerInvariant();
        return string.IsNullOrEmpty(slug) ? $"{prefix}-{suffix}" : $"{prefix}-{slug}-{suffix}";
    }

    private static string Slugify(string value)
    {
        var chars = value.Trim().ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
        var slug = new string(chars);
        while (slug.Contains("--", StringComparison.Ordinal))
        {
            slug = slug.Replace("--", "-", StringComparison.Ordinal);
        }

        slug = slug.Trim('-');
        return slug.Length > 40 ? slug[..40].Trim('-') : slug;
    }
}
