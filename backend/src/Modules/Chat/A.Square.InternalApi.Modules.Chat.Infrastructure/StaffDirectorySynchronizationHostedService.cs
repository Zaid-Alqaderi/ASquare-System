using A.Square.InternalApi.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

public sealed class ChatStaffDirectoryOptions
{
    public const string SectionName = "Chat:StaffDirectory";

    public int SyncIntervalSeconds { get; set; } = 300;
}

internal sealed class StaffDirectorySynchronizationHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<ChatStaffDirectoryOptions> options,
    ILogger<StaffDirectorySynchronizationHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan MinimumInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(MinimumInterval.TotalSeconds, options.Value.SyncIntervalSeconds));
        using var timer = new PeriodicTimer(interval);

        await SynchronizeOnceAsync(stoppingToken);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SynchronizeOnceAsync(stoppingToken);
        }
    }

    private async Task SynchronizeOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var synchronizer = scope.ServiceProvider.GetRequiredService<IStaffDirectorySynchronizer>();
            var result = await synchronizer.SynchronizeAsync(cancellationToken);
            if (!result.SourceAvailable)
            {
                logger.LogWarning("Staff directory synchronization is unavailable; existing directory rows were retained.");
            }
            else
            {
                logger.LogInformation(
                    "Staff directory synchronization completed. Upserted={Upserted} Deactivated={Deactivated}.",
                    result.Upserted,
                    result.Deactivated);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            // A failed source or database cycle must not terminate the host or cause a partial
            // deactivation on the next cycle.
            logger.LogError(
                "Staff directory synchronization failed with {FailureType}; existing directory rows were retained.",
                exception.GetType().Name);
        }
    }
}
