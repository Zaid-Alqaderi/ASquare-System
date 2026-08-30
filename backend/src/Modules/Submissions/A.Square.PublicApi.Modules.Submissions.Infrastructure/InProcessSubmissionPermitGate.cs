using System.Threading.RateLimiting;
using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class InProcessSubmissionPermitGate : ISubmissionPermitGate, IDisposable
{
    private readonly PartitionedRateLimiter<string>? _global;
    private readonly PartitionedRateLimiter<string>? _career;
    private readonly PartitionedRateLimiter<string>? _service;
    private readonly PartitionedRateLimiter<string>? _concurrency;

    public InProcessSubmissionPermitGate(IOptions<SubmissionsOptions> options)
    {
        var rate = options.Value.RateLimiting;
        IsConfigured = IsComplete(rate);
        if (!IsConfigured)
        {
            return;
        }

        _global = CreateWindow("global", rate.Global);
        _career = CreateWindow("career", rate.CareerApplications);
        _service = CreateWindow("service", rate.ServiceRequests);
        _concurrency = PartitionedRateLimiter.Create<string, string>(
            _ => RateLimitPartition.GetConcurrencyLimiter(
                "upload",
                _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = rate.UploadConcurrency.PermitLimit!.Value,
                    QueueLimit = 0,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                }));
    }

    public bool IsConfigured { get; }

    public async ValueTask<SubmissionPermitResult> AcquireAsync(
        SubmissionRouteKind route,
        string partitionKey,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            return new SubmissionPermitResult { RetryAfterSeconds = 1 };
        }

        var leases = new List<RateLimitLease>();
        try
        {
            var global = await _global!.AcquireAsync(partitionKey, 1, cancellationToken);
            if (!global.IsAcquired)
            {
                var retry = RetryAfter(global);
                global.Dispose();
                return new SubmissionPermitResult { RetryAfterSeconds = retry };
            }

            leases.Add(global);

            var routeLimiter = route == SubmissionRouteKind.CareerApplication ? _career! : _service!;
            var routeLease = await routeLimiter.AcquireAsync(partitionKey, 1, cancellationToken);
            if (!routeLease.IsAcquired)
            {
                var retry = RetryAfter(routeLease);
                routeLease.Dispose();
                DisposeLeases(leases);
                return new SubmissionPermitResult { RetryAfterSeconds = retry };
            }

            leases.Add(routeLease);

            var concurrency = await _concurrency!.AcquireAsync(partitionKey, 1, cancellationToken);
            if (!concurrency.IsAcquired)
            {
                var retry = RetryAfter(concurrency);
                concurrency.Dispose();
                DisposeLeases(leases);
                return new SubmissionPermitResult { RetryAfterSeconds = retry };
            }

            leases.Add(concurrency);
            return new SubmissionPermitResult
            {
                Lease = new CombinedLease(leases),
                RetryAfterSeconds = 1,
            };
        }
        catch
        {
            DisposeLeases(leases);
            throw;
        }
    }

    public void Dispose()
    {
        _global?.Dispose();
        _career?.Dispose();
        _service?.Dispose();
        _concurrency?.Dispose();
    }

    private static bool IsComplete(RateLimitingOptions options) =>
        !string.IsNullOrWhiteSpace(options.PartitionPepper)
        && options.Global.PermitLimit is > 0
        && options.Global.WindowSeconds is > 0
        && options.CareerApplications.PermitLimit is > 0
        && options.CareerApplications.WindowSeconds is > 0
        && options.ServiceRequests.PermitLimit is > 0
        && options.ServiceRequests.WindowSeconds is > 0
        && options.UploadConcurrency.PermitLimit is > 0
        && options.UploadConcurrency.QueueLimit == 0;

    private static PartitionedRateLimiter<string> CreateWindow(string name, RateWindowOptions options)
    {
        return PartitionedRateLimiter.Create<string, string>(
            key => RateLimitPartition.GetFixedWindowLimiter(
                $"{name}:{key}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.PermitLimit!.Value,
                    Window = TimeSpan.FromSeconds(options.WindowSeconds!.Value),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                }));
    }

    private static int RetryAfter(RateLimitLease lease)
    {
        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retry)
            && retry is TimeSpan span)
        {
            return Math.Max(1, (int)Math.Ceiling(span.TotalSeconds));
        }

        return 1;
    }

    private static void DisposeLeases(List<RateLimitLease> leases)
    {
        foreach (var lease in leases)
        {
            lease.Dispose();
        }
    }

    private sealed class CombinedLease(List<RateLimitLease> leases) : IDisposable
    {
        public void Dispose() => DisposeLeases(leases);
    }
}
