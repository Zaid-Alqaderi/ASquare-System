namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class ApplicableOpportunity
{
    public required Guid Id { get; init; }

    public required string Slug { get; init; }
}
