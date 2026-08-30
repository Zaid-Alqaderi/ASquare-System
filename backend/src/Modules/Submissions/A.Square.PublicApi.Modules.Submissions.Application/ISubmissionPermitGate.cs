namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class SubmissionPermitResult
{
    public IDisposable? Lease { get; init; }

    public bool Acquired => Lease is not null;

    public int RetryAfterSeconds { get; init; } = 1;
}

public interface ISubmissionPermitGate
{
    bool IsConfigured { get; }

    ValueTask<SubmissionPermitResult> AcquireAsync(
        SubmissionRouteKind route,
        string partitionKey,
        CancellationToken cancellationToken);
}
