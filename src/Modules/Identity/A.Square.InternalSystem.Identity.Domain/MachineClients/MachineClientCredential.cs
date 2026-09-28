namespace A.Square.InternalSystem.Identity.Domain.MachineClients;

public sealed class MachineClientCredential
{
    public Guid Id { get; set; }
    public Guid MachineClientId { get; set; }
    public string SecretHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>1-based, incrementing per <see cref="MachineClientId"/>. History display only, not an ordering key.</summary>
    public int VersionNumber { get; set; }

    /// <summary>
    /// A short, non-sensitive prefix of the plaintext secret (e.g. its first 8 characters), stored alongside the hash
    /// so the UI can render a masked value (<c>AbCd1234••••••••</c>) without ever holding the full secret again.
    /// </summary>
    public string SecretPrefix { get; set; } = string.Empty;
}
