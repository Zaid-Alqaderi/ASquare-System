namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal static class SubmissionsDeadlineCalculator
{
    internal const int DefaultMultipartBodyTimeoutSeconds = 900;
    internal const int DefaultFileInspectionTimeoutSeconds = 60;
    internal const int DefaultBlobStageTimeoutSeconds = 120;
    internal const int DefaultBlobDeleteTimeoutSeconds = 60;
    internal const int DefaultBlobExistenceTimeoutSeconds = 15;
    internal const int DefaultBlobLeaseAcquireTimeoutSeconds = 15;
    internal const int DefaultBlobLeaseReleaseTimeoutSeconds = 3;
    internal const int DefaultBlobLeaseDurationSeconds = 60;
    internal const int DefaultReadinessProbeIntervalSeconds = 60;
    internal const int DefaultReadinessProbeTimeoutSeconds = 15;
    internal const int DefaultReadinessFreshnessSeconds = 180;
    internal const int DefaultDbAcceptanceTimeoutSeconds = 60;
    internal const int DefaultQuarantineCycleTimeoutSeconds = 120;
    internal const int DefaultTempSpoolCycleTimeoutSeconds = 120;
    internal const int MinimumOrphanSafetyMarginSeconds = 60;

    public static int ComputeMaxInFlightSeconds(SubmissionsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Orphan age must exceed every post-stage in-flight deadline that can leave an unreferenced blob.
        var blobStageSeconds = ResolvePositive(
            options.Blob.StageTimeoutSeconds,
            DefaultBlobStageTimeoutSeconds);
        var dbAcceptanceSeconds = ResolvePositive(
            options.Acceptance.DbTimeoutSeconds,
            DefaultDbAcceptanceTimeoutSeconds);
        var blobDeleteSeconds = ResolvePositive(
            options.Blob.DeleteTimeoutSeconds,
            DefaultBlobDeleteTimeoutSeconds);
        var quarantineCycleSeconds = ResolvePositive(
            options.Reconciliation.CycleTimeoutSeconds,
            DefaultQuarantineCycleTimeoutSeconds);

        return blobStageSeconds + dbAcceptanceSeconds + blobDeleteSeconds + quarantineCycleSeconds;
    }

    public static int ComputeMaxRequestPipelineSeconds(SubmissionsOptions options)
    {
        var multipartBodySeconds = ResolvePositive(
            options.Multipart.MultipartBodyTimeoutSeconds,
            options.Multipart.MaxInFlightRequestBodySeconds,
            DefaultMultipartBodyTimeoutSeconds);
        var inspectionSeconds = ResolvePositive(
            options.Multipart.FileInspectionTimeoutSeconds,
            DefaultFileInspectionTimeoutSeconds);

        return multipartBodySeconds
            + inspectionSeconds
            + ComputeMaxInFlightSeconds(options);
    }

    public static int ResolveMinimumOrphanAgeSeconds(SubmissionsOptions options)
    {
        var configured = options.Reconciliation.MinimumOrphanAgeSeconds;
        if (configured <= 0)
        {
            configured = ComputeMaxInFlightSeconds(options) + MinimumOrphanSafetyMarginSeconds;
        }

        return configured;
    }

    public static TimeSpan ResolveMinimumAbandonedAge(SubmissionsOptions options)
    {
        if (options.TempSpool.MinimumAbandonedAgeSeconds > 0)
        {
            return TimeSpan.FromSeconds(options.TempSpool.MinimumAbandonedAgeSeconds);
        }

        var configuredHours = options.TempSpool.AbandonedFileMaxAgeHours <= 0
            ? 24
            : options.TempSpool.AbandonedFileMaxAgeHours;
        var configuredAge = TimeSpan.FromHours(configuredHours);
        var minimumSafeAge = TimeSpan.FromSeconds(
            ComputeMaxRequestPipelineSeconds(options) + MinimumOrphanSafetyMarginSeconds);

        return configuredAge > minimumSafeAge ? configuredAge : minimumSafeAge;
    }

    public static TimeSpan ResolveQuarantineInterval(SubmissionsOptions options)
    {
        var seconds = options.Reconciliation.QuarantineIntervalSeconds;
        return TimeSpan.FromSeconds(seconds > 0 ? seconds : 3600);
    }

    public static TimeSpan ResolveTempSpoolInterval(SubmissionsOptions options)
    {
        if (options.TempSpool.ReconcileIntervalSeconds > 0)
        {
            return TimeSpan.FromSeconds(options.TempSpool.ReconcileIntervalSeconds);
        }

        var minutes = options.TempSpool.ReconciliationIntervalMinutes <= 0
            ? 60
            : options.TempSpool.ReconciliationIntervalMinutes;
        return TimeSpan.FromMinutes(minutes);
    }

    public static TimeSpan ResolveQuarantineCycleTimeout(SubmissionsOptions options)
        => TimeSpan.FromSeconds(
            ResolvePositive(options.Reconciliation.CycleTimeoutSeconds, DefaultQuarantineCycleTimeoutSeconds));

    public static TimeSpan ResolveTempSpoolCycleTimeout(SubmissionsOptions options)
        => TimeSpan.FromSeconds(
            ResolvePositive(options.TempSpool.CycleTimeoutSeconds, DefaultTempSpoolCycleTimeoutSeconds));

    public static bool OrphanAgeIsValid(SubmissionsOptions options)
    {
        if (options.Reconciliation.MinimumOrphanAgeSeconds <= 0)
        {
            return true;
        }

        return options.Reconciliation.MinimumOrphanAgeSeconds
            >= ComputeMaxInFlightSeconds(options) + MinimumOrphanSafetyMarginSeconds;
    }

    public static bool AbandonedAgeIsValid(SubmissionsOptions options)
    {
        if (options.TempSpool.MinimumAbandonedAgeSeconds <= 0)
        {
            return true;
        }

        return options.TempSpool.MinimumAbandonedAgeSeconds
            >= ComputeMaxRequestPipelineSeconds(options) + MinimumOrphanSafetyMarginSeconds;
    }

    public static TimeSpan ResolveReadinessProbeInterval(SubmissionsOptions options)
    {
        _ = options;
        return TimeSpan.FromSeconds(DefaultReadinessProbeIntervalSeconds);
    }

    public static TimeSpan ResolveReadinessProbeTimeout(SubmissionsOptions options)
    {
        _ = options;
        return TimeSpan.FromSeconds(DefaultReadinessProbeTimeoutSeconds);
    }

    public static TimeSpan ResolveReadinessFreshness(SubmissionsOptions options)
    {
        var seconds = options.Blob.ReadinessFreshnessSeconds is > 0
            ? options.Blob.ReadinessFreshnessSeconds.Value
            : DefaultReadinessFreshnessSeconds;
        return TimeSpan.FromSeconds(seconds);
    }

    public static bool ReadinessFreshnessIsValid(SubmissionsOptions options)
    {
        var freshness = ResolveReadinessFreshness(options);
        var interval = ResolveReadinessProbeInterval(options);
        var probeTimeout = ResolveReadinessProbeTimeout(options);
        return freshness > probeTimeout
            && freshness >= interval
            && freshness <= TimeSpan.FromSeconds(DefaultReadinessProbeIntervalSeconds * 5);
    }

    public static bool LeaseDurationIsValid(SubmissionsOptions options)
    {
        if (options.Blob.LeaseDurationSeconds is null or <= 0)
        {
            return true;
        }

        return options.Blob.LeaseDurationSeconds is >= AzureQuarantineBlobStorage.MinLeaseDurationSeconds
            and <= AzureQuarantineBlobStorage.MaxLeaseDurationSeconds;
    }

    private static int ResolvePositive(int? primary, int fallback)
        => primary is > 0 ? primary.Value : fallback;

    private static int ResolvePositive(int? primary, int secondary, int fallback)
    {
        if (primary is > 0)
        {
            return primary.Value;
        }

        return secondary > 0 ? secondary : fallback;
    }
}
