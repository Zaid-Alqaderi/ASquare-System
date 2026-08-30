namespace A.Square.PublicApi.Modules.Careers.Domain;

public static class CareerOpportunityStatuses
{
    public const string Draft = "Draft";
    public const string Open = "Open";
    public const string Closed = "Closed";
    public const string Archived = "Archived";

    public static readonly IReadOnlyList<string> All =
    [
        Draft,
        Open,
        Closed,
        Archived,
    ];
}
