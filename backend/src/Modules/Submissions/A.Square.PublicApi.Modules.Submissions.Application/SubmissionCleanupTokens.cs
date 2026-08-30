namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class SubmissionCleanupTokens
{
    public static CancellationTokenSource CreateIndependent(TimeSpan timeout)
    {
        var source = new CancellationTokenSource();
        if (timeout > TimeSpan.Zero)
        {
            source.CancelAfter(timeout);
        }

        return source;
    }
}
