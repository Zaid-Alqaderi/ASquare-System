using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class QuarantineBlobContainerReadiness : IQuarantineBlobReadiness
{
    private readonly TimeProvider _timeProvider;
    private readonly IOptions<SubmissionsOptions> _options;
    private readonly IHostEnvironment _environment;
    private long _verifiedAtTicks;
    private string? _verifiedIdentity;
    private int _cleared;

    public QuarantineBlobContainerReadiness(
        TimeProvider timeProvider,
        IOptions<SubmissionsOptions> options,
        IHostEnvironment environment)
    {
        _timeProvider = timeProvider;
        _options = options;
        _environment = environment;
    }

    public bool IsPrivateContainerVerified
    {
        get
        {
            if (Volatile.Read(ref _cleared) == 1)
            {
                return false;
            }

            var verifiedAtTicks = Interlocked.Read(ref _verifiedAtTicks);
            if (verifiedAtTicks == 0)
            {
                return false;
            }

            var options = _options.Value;
            if (!BlobProviderConfiguration.IsConfigured(options, _environment))
            {
                return false;
            }

            var identity = Volatile.Read(ref _verifiedIdentity);
            if (!string.Equals(identity, BlobProviderConfiguration.Identity(options), StringComparison.Ordinal))
            {
                return false;
            }

            var verifiedAt = new DateTimeOffset(verifiedAtTicks, TimeSpan.Zero);
            var age = _timeProvider.GetUtcNow() - verifiedAt;
            return age >= TimeSpan.Zero
                && age <= SubmissionsDeadlineCalculator.ResolveReadinessFreshness(options);
        }
    }

    internal void RecordSuccessfulProbe(string configurationIdentity)
    {
        Volatile.Write(ref _cleared, 0);
        Volatile.Write(ref _verifiedIdentity, configurationIdentity);
        Interlocked.Exchange(ref _verifiedAtTicks, _timeProvider.GetUtcNow().UtcTicks);
    }

    public void Clear()
    {
        Volatile.Write(ref _cleared, 1);
        Volatile.Write(ref _verifiedIdentity, null);
        Interlocked.Exchange(ref _verifiedAtTicks, 0);
    }
}

internal sealed class AlwaysVerifiedQuarantineBlobReadiness : IQuarantineBlobReadiness
{
    public AlwaysVerifiedQuarantineBlobReadiness(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (environment.IsProduction())
        {
            throw new InvalidOperationException(
                "Always-verified quarantine blob readiness cannot be registered in Production.");
        }
    }

    public bool IsPrivateContainerVerified => true;

    public void Clear()
    {
    }
}

internal sealed class QuarantineBlobContainerReadinessHostedService : BackgroundService
{
    private readonly QuarantineBlobContainerReadiness _readiness;
    private readonly IQuarantineBlobStorage _blobStorage;
    private readonly IOptions<SubmissionsOptions> _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<QuarantineBlobContainerReadinessHostedService> _logger;
    private string? _lastIdentity;

    public QuarantineBlobContainerReadinessHostedService(
        QuarantineBlobContainerReadiness readiness,
        IQuarantineBlobStorage blobStorage,
        IOptions<SubmissionsOptions> options,
        IHostEnvironment environment,
        ILogger<QuarantineBlobContainerReadinessHostedService> logger)
    {
        _readiness = readiness;
        _blobStorage = blobStorage;
        _options = options;
        _environment = environment;
        _logger = logger;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _readiness.Clear();
        await base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await ProbeOnceAsync(stoppingToken);
            try
            {
                await Task.Delay(
                    SubmissionsDeadlineCalculator.ResolveReadinessProbeInterval(_options.Value),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _readiness.Clear();
    }

    internal async Task ProbeOnceAsync(CancellationToken stoppingToken)
    {
        var options = _options.Value;
        var identity = BlobProviderConfiguration.Identity(options);
        if (!string.Equals(_lastIdentity, identity, StringComparison.Ordinal))
        {
            _readiness.Clear();
            _lastIdentity = identity;
        }

        if (!BlobProviderConfiguration.IsConfigured(options, _environment))
        {
            _readiness.Clear();
            return;
        }

        if (!_environment.IsProduction() && options.Blob.UseDevelopmentEmulator)
        {
            _readiness.RecordSuccessfulProbe(identity);
            return;
        }

        if (_blobStorage is not AzureQuarantineBlobStorage azureStorage)
        {
            _readiness.Clear();
            return;
        }

        try
        {
            using var probeCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            probeCts.CancelAfter(SubmissionsDeadlineCalculator.ResolveReadinessProbeTimeout(options));
            await azureStorage.VerifyPrivateContainerAsync(probeCts.Token);
            _readiness.RecordSuccessfulProbe(identity);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _readiness.Clear();
            _logger.LogWarning(
                exception,
                "Quarantine blob private-container readiness probe failed.");
        }
    }
}
