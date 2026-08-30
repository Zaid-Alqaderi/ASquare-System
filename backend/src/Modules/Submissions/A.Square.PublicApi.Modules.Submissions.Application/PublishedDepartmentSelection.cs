namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class PublishedDepartmentSelection
{
    public required Guid DepartmentId { get; init; }

    public required string DepartmentSlug { get; init; }

    public Guid? ServiceId { get; init; }

    public string? ServiceSlug { get; init; }
}
