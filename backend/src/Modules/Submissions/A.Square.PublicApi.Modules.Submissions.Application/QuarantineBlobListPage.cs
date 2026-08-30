namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class QuarantineBlobListPage
{
    public required IReadOnlyList<QuarantineBlobCandidate> Entries { get; init; }

    /// <summary>Opaque provider continuation for the next page. Null when the listing is exhausted.</summary>
    public string? ContinuationToken { get; init; }

    public bool EndOfListing { get; init; }
}

public sealed class QuarantineEnumerationCursor
{
    public string? ContinuationToken { get; init; }

    /// <summary>Entries already examined on the page identified by <see cref="ContinuationToken"/>.</summary>
    public int PageOffset { get; init; }

    public static QuarantineEnumerationCursor Start { get; } = new();
}
