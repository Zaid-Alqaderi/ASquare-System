using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class ContactChannel : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public Guid CompanyProfileId { get; set; }

    public string? CanonicalChannelKey { get; set; }

    public required string ChannelType { get; set; }

    public required string Label { get; set; }

    public required string Value { get; set; }

    public string? Url { get; set; }

    public bool IsPublished { get; set; }

    public int DisplayOrder { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public ContactChannelRevision? ActiveDraftRevision { get; set; }

    public ContactChannelRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public Guid RowVersion { get; set; }

    public DateTimeOffset? CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
}
