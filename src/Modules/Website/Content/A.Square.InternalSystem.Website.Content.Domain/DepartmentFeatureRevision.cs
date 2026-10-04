namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class DepartmentFeatureRevision
{
    public Guid Id { get; set; }

    public Guid DepartmentRevisionId { get; set; }

    public required string Title { get; set; }

    /// <summary>
    /// Optional approved feature body. Null means no approved description exists.
    /// </summary>
    public string? Description { get; set; }

    public int DisplayOrder { get; set; }
}
