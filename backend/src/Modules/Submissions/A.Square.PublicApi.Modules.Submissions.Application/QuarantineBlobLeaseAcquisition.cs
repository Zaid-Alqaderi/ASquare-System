namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class QuarantineBlobLeaseAcquisition
{
    public static async Task<IReadOnlyList<IQuarantineBlobLease>> AcquireSortedAsync(
        IQuarantineBlobStorage storage,
        IEnumerable<string> storageKeys,
        CancellationToken cancellationToken,
        TimeSpan releaseBudget,
        ISubmissionAcceptanceTestCoordination? testCoordination = null)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(storageKeys);

        var ordered = storageKeys
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();
        if (ordered.Length == 0)
        {
            return [];
        }

        var acquired = new List<IQuarantineBlobLease>(ordered.Length);
        try
        {
            foreach (var storageKey in ordered)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var lease = await storage.AcquireLeaseAsync(storageKey, cancellationToken);
                acquired.Add(lease);
                testCoordination?.NotifyBlobLeaseAcquired(cancellationToken);
            }

            return acquired;
        }
        catch
        {
            await ReleaseQuietlyAsync(acquired, releaseBudget);
            throw;
        }
    }

    public static async Task ReleaseQuietlyAsync(
        IEnumerable<IQuarantineBlobLease> leases,
        TimeSpan totalBudget)
    {
        ArgumentNullException.ThrowIfNull(leases);

        var ordered = leases as IList<IQuarantineBlobLease> ?? leases.ToList();
        if (ordered.Count == 0)
        {
            return;
        }

        var budget = totalBudget > TimeSpan.Zero ? totalBudget : TimeSpan.FromSeconds(3);
        using var cleanup = SubmissionCleanupTokens.CreateIndependent(budget);
        foreach (var lease in ordered)
        {
            if (lease.IsAbandonedUntilExpiry)
            {
                try
                {
                    await lease.DisposeAsync();
                }
                catch
                {
                }

                continue;
            }

            if (cleanup.IsCancellationRequested)
            {
                try
                {
                    lease.AbandonUntilExpiry();
                }
                catch
                {
                }

                try
                {
                    await lease.DisposeAsync();
                }
                catch
                {
                }

                continue;
            }

            try
            {
                await lease.ReleaseAsync(cleanup.Token);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    lease.AbandonUntilExpiry();
                }
                catch
                {
                }
            }
            catch
            {
                try
                {
                    lease.AbandonUntilExpiry();
                }
                catch
                {
                }
            }

            try
            {
                await lease.DisposeAsync();
            }
            catch
            {
            }
        }
    }
}
