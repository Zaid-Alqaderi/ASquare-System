using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Identity.Domain.MachineClients;

public sealed class MachineClient : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public MachineClientStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DisabledAt { get; set; }

    /// <summary>Which Secret Management tab this credential belongs to. Seeded/legacy clients default to ApiKey.</summary>
    public MachineClientCategory Category { get; set; } = MachineClientCategory.ApiKey;

    public string? Description { get; set; }

    /// <summary>
    /// The external provider, internal worker/service, or website/application this credential belongs to — the
    /// Secret Management UI labels this field differently per tab, but it is one domain concept.
    /// </summary>
    public string? Consumer { get; set; }

    public string? Notes { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }

    /// <summary>Null for system-seeded clients (e.g. the original <c>main-website-api</c> BFF client) with no employee actor.</summary>
    public Guid? CreatedByEmployeeId { get; set; }

    public DateTimeOffset? LastRotatedAt { get; set; }
    public Guid? LastRotatedByEmployeeId { get; set; }

    public Guid RowVersion { get; set; }
}
