using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class ConfigurationSubmissionReadiness
    : ISubmissionReadiness, ISubmissionTransportSettings, ISubmissionCleanupSettings
{
    private readonly SubmissionsOptions _options;
    private readonly ISubmissionLaunchCapabilities _capabilities;
    private readonly ISubmissionPermitGate _permitGate;
    private readonly IQuarantineBlobReadiness _blobReadiness;
    private readonly ISubmissionCleanupSupervisor _cleanupSupervisor;
    private readonly SqliteSpoolLedger _spoolLedger;
    private readonly IHostEnvironment _environment;
    private readonly bool _hasInvalidSettings;
    public ConfigurationSubmissionReadiness(
        IOptions<SubmissionsOptions> options,
        ISubmissionLaunchCapabilities capabilities,
        ISubmissionPermitGate permitGate,
        IQuarantineBlobReadiness blobReadiness,
        ISubmissionCleanupSupervisor cleanupSupervisor,
        SqliteSpoolLedger spoolLedger,
        IHostEnvironment environment)
    {
        _options = options.Value;
        _capabilities = capabilities;
        _permitGate = permitGate;
        _blobReadiness = blobReadiness;
        _cleanupSupervisor = cleanupSupervisor;
        _spoolLedger = spoolLedger;
        _environment = environment;
        _hasInvalidSettings = HasInvalidSettings(_options, _environment);
        PublicPrivacyPolicyVersion = ResolvePublicPrivacyVersion(_options.PrivacyPolicyVersion, _hasInvalidSettings);
        StaffNotificationRecipient = string.IsNullOrWhiteSpace(_options.StaffNotificationRecipient)
            ? null
            : _options.StaffNotificationRecipient.Trim();
        CanProduceSettingsRepresentation = !_hasInvalidSettings;
        CareerRequestLimitBytes = SubmissionFileLimits.MaxCareerCvBytes
            + Math.Max(0, _options.Multipart.CareerOverheadBytes ?? 0);
        ServiceRequestLimitBytes = SubmissionFileLimits.MaxServiceAttachmentTotalBytes
            + Math.Max(0, _options.Multipart.ServiceOverheadBytes ?? 0);
        MaxBoundaryLength = _options.Multipart.MaxBoundaryLength;
        MaxHeaderCount = _options.Multipart.MaxHeaderCount;
        MaxFieldCount = _options.Multipart.MaxFieldCount;
        MaxScalarFieldBytes = _options.Multipart.MaxScalarFieldBytes;
        MultipartBodyTimeout = TimeSpan.FromSeconds(
            _options.Multipart.MultipartBodyTimeoutSeconds is > 0
                ? _options.Multipart.MultipartBodyTimeoutSeconds.Value
                : _options.Multipart.MaxInFlightRequestBodySeconds > 0
                    ? _options.Multipart.MaxInFlightRequestBodySeconds
                    : SubmissionsDeadlineCalculator.DefaultMultipartBodyTimeoutSeconds);
        FileInspectionTimeout = TimeSpan.FromSeconds(
            _options.Multipart.FileInspectionTimeoutSeconds is > 0
                ? _options.Multipart.FileInspectionTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultFileInspectionTimeoutSeconds);
        BlobCompensationDeleteTimeout = TimeSpan.FromSeconds(
            _options.Blob.DeleteTimeoutSeconds is > 0
                ? _options.Blob.DeleteTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobDeleteTimeoutSeconds);
        BlobExistenceTimeout = TimeSpan.FromSeconds(
            _options.Blob.ExistenceTimeoutSeconds is > 0
                ? _options.Blob.ExistenceTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobExistenceTimeoutSeconds);
        BlobLeaseAcquireTimeout = TimeSpan.FromSeconds(
            _options.Blob.LeaseAcquireTimeoutSeconds is > 0
                ? _options.Blob.LeaseAcquireTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobLeaseAcquireTimeoutSeconds);
        BlobLeaseReleaseTimeout = TimeSpan.FromSeconds(
            _options.Blob.LeaseReleaseTimeoutSeconds is > 0
                ? _options.Blob.LeaseReleaseTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobLeaseReleaseTimeoutSeconds);
        BlobStageTimeout = TimeSpan.FromSeconds(
            _options.Blob.StageTimeoutSeconds is > 0
                ? _options.Blob.StageTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobStageTimeoutSeconds);
        DatabaseAcceptanceTimeout = TimeSpan.FromSeconds(
            _options.Acceptance.DbTimeoutSeconds is > 0
                ? _options.Acceptance.DbTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultDbAcceptanceTimeoutSeconds);
        AmbiguousOutcomeResolutionTimeout = DatabaseAcceptanceTimeout;
        QuarantineReconciliationCycleTimeout =
            SubmissionsDeadlineCalculator.ResolveQuarantineCycleTimeout(_options);
        TempSpoolReconciliationCycleTimeout =
            SubmissionsDeadlineCalculator.ResolveTempSpoolCycleTimeout(_options);
    }
    public bool CanProduceSettingsRepresentation { get; }
    public bool CareerApplicationsAreEffectivelyEnabled =>
        CanProduceSettingsRepresentation
        && _options.CareerApplications.Enabled
        && LaunchCapabilitiesSatisfied()
        && TurnstileIsReady()
        && BlobIsReady()
        && _permitGate.IsConfigured
        && CleanupSupervisorIsHealthy()
        && TempSpoolIsReady()
        && MultipartIsReady()
        && PrivacyPolicyVersions.IsPublishedFormat(PublicPrivacyPolicyVersion);
    public bool ServiceRequestsAreEffectivelyEnabled =>
        CanProduceSettingsRepresentation
        && _options.ServiceRequests.Enabled
        && LaunchCapabilitiesSatisfied()
        && TurnstileIsReady()
        && BlobIsReady()
        && _permitGate.IsConfigured
        && CleanupSupervisorIsHealthy()
        && TempSpoolIsReady()
        && MultipartIsReady()
        && PrivacyPolicyVersions.IsPublishedFormat(PublicPrivacyPolicyVersion)
        && !string.IsNullOrWhiteSpace(StaffNotificationRecipient);
    public string PublicPrivacyPolicyVersion { get; }
    public string? StaffNotificationRecipient { get; }
    public long CareerRequestLimitBytes { get; }
    public long ServiceRequestLimitBytes { get; }
    public int MaxBoundaryLength { get; }
    public int MaxHeaderCount { get; }
    public int MaxFieldCount { get; }
    public int MaxScalarFieldBytes { get; }
    public TimeSpan MultipartBodyTimeout { get; }
    public TimeSpan FileInspectionTimeout { get; }
    public TimeSpan BlobCompensationDeleteTimeout { get; }
    public TimeSpan BlobExistenceTimeout { get; }
    public TimeSpan BlobLeaseAcquireTimeout { get; }
    public TimeSpan BlobLeaseReleaseTimeout { get; }
    public TimeSpan BlobStageTimeout { get; }
    public TimeSpan DatabaseAcceptanceTimeout { get; }
    public TimeSpan AmbiguousOutcomeResolutionTimeout { get; }
    public TimeSpan QuarantineReconciliationCycleTimeout { get; }
    public TimeSpan TempSpoolReconciliationCycleTimeout { get; }
    private bool LaunchCapabilitiesSatisfied() =>
        _capabilities.ScanResultProcessingIsReady
        && _capabilities.ReceiptDeliveryIsReady
        && _capabilities.InternalInboxIsReady
        && _capabilities.MalwareScanningOperationsAreReady
        && _capabilities.CostSuitabilityIsApproved
        && _capabilities.PrivacyNoticeIsPublished;
    private bool TurnstileIsReady()
    {
        var turnstile = _options.Turnstile;
        if (string.IsNullOrWhiteSpace(turnstile.Secret)
            || string.IsNullOrWhiteSpace(turnstile.SiteverifyUri)
            || turnstile.TimeoutSeconds is null or <= 0)
        {
            return false;
        }
        if (!Uri.TryCreate(turnstile.SiteverifyUri, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }
        if (_environment.IsProduction())
        {
            if (!TurnstileSiteverify.IsCanonicalProductionUri(uri))
            {
                return false;
            }
            if (GetNormalizedTurnstileHostnames(_options).Count == 0)
            {
                return false;
            }
        }
        return true;
    }
    private bool BlobIsReady()
    {
        if (!BlobProviderConfiguration.IsConfigured(_options, _environment))
        {
            return false;
        }
        // Production and Development-with-real-Azure require a live private-container probe.
        // Development emulator is treated as verified by QuarantineBlobContainerReadiness.
        return _blobReadiness.IsPrivateContainerVerified;
    }
    // Acceptance depends on the supervisor being able to admit and clean up an owned session. Once it
    // stops accepting reservations, the process can no longer bound session cleanup, so acceptance
    // must fail closed instead of opening sessions it cannot account for.
    private bool CleanupSupervisorIsHealthy() =>
        _cleanupSupervisor.IsAcceptingReservations && !_cleanupSupervisor.IsAcceptanceSaturated;
    private bool TempSpoolIsReady() =>
        _spoolLedger.TryEnsureReady(CancellationToken.None, out _);
    private bool MultipartIsReady() =>
        _options.Multipart.CareerOverheadBytes is > 0
        && _options.Multipart.ServiceOverheadBytes is > 0
        && _options.Multipart.MaxBoundaryLength is > 0
        && _options.Multipart.MaxHeaderCount is > 0
        && _options.Multipart.MaxFieldCount is > 0
        && _options.Multipart.MaxScalarFieldBytes is > 0;
    private static bool HasInvalidSettings(SubmissionsOptions options, IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(options.PrivacyPolicyVersion)
            && options.PrivacyPolicyVersion != PrivacyPolicyVersions.UnpublishedPlaceholder
            && !PrivacyPolicyVersions.IsPublishedFormat(options.PrivacyPolicyVersion.Trim()))
        {
            return true;
        }
        if (options.Turnstile.TimeoutSeconds is < 0)
        {
            return true;
        }
        var hostnameNormalization = TurnstileExpectedHostnames.Normalize(options.Turnstile.ExpectedHostnames);
        if (hostnameNormalization.HasInvalidEntries)
        {
            return true;
        }
        if (TurnstileConfigurationIsInconsistent(options, environment))
        {
            return true;
        }
        if (!string.Equals(
                options.Blob.ContainerName,
                AzureQuarantineBlobStorage.ContainerName,
                StringComparison.Ordinal))
        {
            return true;
        }
        if (environment.IsProduction())
        {
            if (hostnameNormalization.Hostnames.Count == 0
                || options.Blob.UseDevelopmentEmulator
                || !Uri.TryCreate(options.Blob.ServiceUri, UriKind.Absolute, out var productionBlobUri))
            {
                return true;
            }
            try
            {
                AzureQuarantineBlobStorage.ValidateProductionBlobEndpoint(
                    productionBlobUri,
                    options.Blob.AccountName);
            }
            catch (InvalidOperationException)
            {
                return true;
            }
            if (!TurnstileSiteverify.IsCanonicalProductionUri(options.Turnstile.SiteverifyUri))
            {
                return true;
            }
            if (string.IsNullOrWhiteSpace(options.TempSpool.RootPath)
                || string.IsNullOrWhiteSpace(options.TempSpool.InstanceId)
                || options.TempSpool.MaxTrackedSpools <= 0
                || options.TempSpool.MaxTrackedFiles <= 0
                || options.TempSpool.MaxTrackedEntries <= 0
                || options.TempSpool.MaxReservedBytes <= 0
                || options.TempSpool.SqliteMaxPageCount <= 0
                || options.TempSpool.WalHeadroomBytes <= 0
                || options.TempSpool.MinFreeSpaceBytes <= 0
                || options.Supervisor.MaxAcceptanceSessions <= 0
                || options.Supervisor.MaxReconciliationSessions <= 0
                || options.Supervisor.SafetyMargin < 0)
            {
                return true;
            }
        }
        if (options.Multipart.CareerOverheadBytes is <= 0
            || options.Multipart.ServiceOverheadBytes is <= 0)
        {
            return true;
        }
        if (options.Multipart.MaxBoundaryLength <= 0
            || options.Multipart.MaxHeaderCount <= 0
            || options.Multipart.MaxFieldCount <= 0
            || options.Multipart.MaxScalarFieldBytes <= 0)
        {
            return true;
        }
        if (RateLimitingConfigurationIsInconsistent(options.RateLimiting))
        {
            return true;
        }
        if (options.Multipart.MultipartBodyTimeoutSeconds is < 0
            || options.Blob.StageTimeoutSeconds is < 0
            || options.Blob.DeleteTimeoutSeconds is < 0
            || options.Blob.ExistenceTimeoutSeconds is < 0
            || options.Blob.LeaseAcquireTimeoutSeconds is < 0
            || options.Blob.LeaseReleaseTimeoutSeconds is < 0
            || options.Blob.LeaseDurationSeconds is < 0
            || options.Blob.ReadinessFreshnessSeconds is < 0
            || options.Blob.TimeoutSeconds is < 0
            || options.Acceptance.DbTimeoutSeconds is < 0
            || options.Reconciliation.QuarantineIntervalSeconds is < 0
            || options.Reconciliation.MinimumOrphanAgeSeconds is < 0
            || options.Reconciliation.QuarantineBatchSize is < 0
            || options.TempSpool.ReconcileIntervalSeconds is < 0
            || options.TempSpool.MinimumAbandonedAgeSeconds is < 0)
        {
            return true;
        }
        if (!SubmissionsDeadlineCalculator.OrphanAgeIsValid(options)
            || !SubmissionsDeadlineCalculator.AbandonedAgeIsValid(options)
            || !SubmissionsDeadlineCalculator.ReadinessFreshnessIsValid(options)
            || !SubmissionsDeadlineCalculator.LeaseDurationIsValid(options))
        {
            return true;
        }
        return false;
    }
    private static bool TurnstileConfigurationIsInconsistent(
        SubmissionsOptions options,
        IHostEnvironment environment)
    {
        var turnstile = options.Turnstile;
        var anyConfigured = !string.IsNullOrWhiteSpace(turnstile.Secret)
            || turnstile.TimeoutSeconds is not null
            || turnstile.ExpectedHostnames.Count > 0
            || environment.IsProduction()
            || (!string.IsNullOrWhiteSpace(turnstile.SiteverifyUri)
                && !string.Equals(
                    turnstile.SiteverifyUri,
                    TurnstileSiteverify.CanonicalProductionUri,
                    StringComparison.Ordinal));
        // Default appsettings ships an HTTPS Siteverify URI with an empty secret.
        // That incomplete default must still allow a disabled settings representation.
        if (!anyConfigured
            && !string.IsNullOrWhiteSpace(turnstile.SiteverifyUri)
            && Uri.TryCreate(turnstile.SiteverifyUri, UriKind.Absolute, out var defaultUri)
            && defaultUri.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrWhiteSpace(turnstile.Secret)
            && turnstile.TimeoutSeconds is null)
        {
            return false;
        }
        if (!anyConfigured)
        {
            // Non-default Siteverify URI still needs validation when present.
            if (!string.IsNullOrWhiteSpace(turnstile.SiteverifyUri)
                && (!Uri.TryCreate(turnstile.SiteverifyUri, UriKind.Absolute, out var uri)
                    || uri.Scheme != Uri.UriSchemeHttps))
            {
                return true;
            }
            return false;
        }
        if (string.IsNullOrWhiteSpace(turnstile.Secret)
            || turnstile.TimeoutSeconds is null or <= 0
            || string.IsNullOrWhiteSpace(turnstile.SiteverifyUri)
            || !Uri.TryCreate(turnstile.SiteverifyUri, UriKind.Absolute, out var configuredUri)
            || configuredUri.Scheme != Uri.UriSchemeHttps)
        {
            return true;
        }
        if (environment.IsProduction() && !TurnstileSiteverify.IsCanonicalProductionUri(configuredUri))
        {
            return true;
        }
        return false;
    }
    private static bool RateLimitingConfigurationIsInconsistent(RateLimitingOptions rate)
    {
        var anyConfigured = !string.IsNullOrWhiteSpace(rate.PartitionPepper)
            || rate.Global.PermitLimit is not null
            || rate.Global.WindowSeconds is not null
            || rate.CareerApplications.PermitLimit is not null
            || rate.CareerApplications.WindowSeconds is not null
            || rate.ServiceRequests.PermitLimit is not null
            || rate.ServiceRequests.WindowSeconds is not null
            || rate.UploadConcurrency.PermitLimit is not null
            || rate.UploadConcurrency.QueueLimit != 0;
        if (!anyConfigured)
        {
            return false;
        }
        return string.IsNullOrWhiteSpace(rate.PartitionPepper)
            || rate.Global.PermitLimit is null or <= 0
            || rate.Global.WindowSeconds is null or <= 0
            || rate.CareerApplications.PermitLimit is null or <= 0
            || rate.CareerApplications.WindowSeconds is null or <= 0
            || rate.ServiceRequests.PermitLimit is null or <= 0
            || rate.ServiceRequests.WindowSeconds is null or <= 0
            || rate.UploadConcurrency.PermitLimit is null or <= 0
            || rate.UploadConcurrency.QueueLimit != 0;
    }
    private static string ResolvePublicPrivacyVersion(string? configured, bool invalid)
    {
        if (invalid)
        {
            return PrivacyPolicyVersions.UnpublishedPlaceholder;
        }
        var trimmed = string.IsNullOrWhiteSpace(configured) ? null : configured.Trim();
        if (trimmed is null || trimmed == PrivacyPolicyVersions.UnpublishedPlaceholder)
        {
            return PrivacyPolicyVersions.UnpublishedPlaceholder;
        }
        return trimmed;
    }
    internal static IReadOnlyList<string> GetNormalizedTurnstileHostnames(SubmissionsOptions options) =>
        TurnstileExpectedHostnames.Normalize(options.Turnstile.ExpectedHostnames).Hostnames;
}
