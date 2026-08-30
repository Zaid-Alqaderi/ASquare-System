namespace A.Square.PublicApi.Modules.CompanyContent.Domain;

public sealed class ContactChannelRevision
{
    public Guid Id { get; set; }

    public Guid ContactChannelId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public required string ChannelType { get; set; }

    public required string Label { get; set; }

    public required string Value { get; set; }

    public string? Url { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
