namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

public sealed class SubmissionsOptions
{
    public const string SectionName = "Submissions";

    public FeatureSwitchOptions CareerApplications { get; set; } = new();

    public FeatureSwitchOptions ServiceRequests { get; set; } = new();

    public string? PrivacyPolicyVersion { get; set; }

    public string? StaffNotificationRecipient { get; set; }

    public TurnstileOptions Turnstile { get; set; } = new();

    public BlobOptions Blob { get; set; } = new();

    public RateLimitingOptions RateLimiting { get; set; } = new();

    public MultipartOptions Multipart { get; set; } = new();

    public TempSpoolOptions TempSpool { get; set; } = new();

    public AcceptanceOptions Acceptance { get; set; } = new();

    public ReconciliationOptions Reconciliation { get; set; } = new();

    public CleanupSupervisorOptions Supervisor { get; set; } = new();
}

public sealed class CleanupSupervisorOptions
{
    internal const int DefaultMaxAcceptanceSessions = 8;
    internal const int DefaultMaxReconciliationSessions = 2;
    internal const int DefaultSafetyMargin = 2;

    /// <summary>Owned non-pooled sessions public acceptance may hold at once.</summary>
    public int MaxAcceptanceSessions { get; set; } = DefaultMaxAcceptanceSessions;

    /// <summary>Owned sessions reconciliation may hold at once; acceptance cannot borrow from this quota.</summary>
    public int MaxReconciliationSessions { get; set; } = DefaultMaxReconciliationSessions;

    /// <summary>
    /// Never-allocated headroom above both quotas. It keeps total owned sessions below the database
    /// connection ceiling while converted cleanup jobs still hold their sessions.
    /// </summary>
    public int SafetyMargin { get; set; } = DefaultSafetyMargin;

    /// <summary>Bound for waiting on a session reservation before the caller fails closed.</summary>
    public int ReservationTimeoutMilliseconds { get; set; } = 250;

    /// <summary>Wall-clock bound for one converted cleanup job.</summary>
    public int JobDeadlineSeconds { get; set; } = 30;
}

public sealed class FeatureSwitchOptions
{
    public bool Enabled { get; set; }
}

public sealed class TurnstileOptions
{
    public string SiteverifyUri { get; set; } = "https://challenges.cloudflare.com/turnstile/v0/siteverify";

    public string? Secret { get; set; }

    public int? TimeoutSeconds { get; set; }

    public List<string> ExpectedHostnames { get; set; } = [];
}

public sealed class BlobOptions
{
    public string? ServiceUri { get; set; }

    public string? AccountName { get; set; }

    public string ContainerName { get; set; } = "submission-quarantine";

    public bool UseDevelopmentEmulator { get; set; }

    /// <summary>Azure SDK network/retry timeout.</summary>
    public int? TimeoutSeconds { get; set; }

    /// <summary>Per-operation stage upload timeout.</summary>
    public int? StageTimeoutSeconds { get; set; }

    /// <summary>Per-operation delete/compensation timeout.</summary>
    public int? DeleteTimeoutSeconds { get; set; }

    /// <summary>Per-operation Blob HEAD/existence timeout.</summary>
    public int? ExistenceTimeoutSeconds { get; set; }

    /// <summary>Per-operation Blob lease acquisition timeout.</summary>
    public int? LeaseAcquireTimeoutSeconds { get; set; }

    /// <summary>
    /// Total independent cleanup budget for releasing a lease set after acceptance or
    /// reconciliation. Release uses no long Azure retry policy; leftover finite leases
    /// are abandoned to expire if the budget elapses.
    /// </summary>
    public int? LeaseReleaseTimeoutSeconds { get; set; }

    /// <summary>Finite Azure Blob lease duration in seconds (15-60).</summary>
    public int? LeaseDurationSeconds { get; set; }

    /// <summary>How long a successful private-container probe remains valid.</summary>
    public int? ReadinessFreshnessSeconds { get; set; }
}

public sealed class RateLimitingOptions
{
    public string? PartitionPepper { get; set; }

    public RateWindowOptions Global { get; set; } = new();

    public RateWindowOptions CareerApplications { get; set; } = new();

    public RateWindowOptions ServiceRequests { get; set; } = new();

    public ConcurrencyOptions UploadConcurrency { get; set; } = new();
}

public sealed class RateWindowOptions
{
    public int? PermitLimit { get; set; }

    public int? WindowSeconds { get; set; }
}

public sealed class ConcurrencyOptions
{
    public int? PermitLimit { get; set; }

    public int QueueLimit { get; set; }
}

public sealed class MultipartOptions
{
    public long? CareerOverheadBytes { get; set; }

    public long? ServiceOverheadBytes { get; set; }

    public int MaxBoundaryLength { get; set; } = 70;

    public int MaxHeaderCount { get; set; } = 16;

    public int MaxFieldCount { get; set; } = 20;

    public int MaxScalarFieldBytes { get; set; } = 16_384;

    public int MaxInFlightMultipartSeconds { get; set; } = 600;

    public int MaxInFlightRequestBodySeconds { get; set; } = 900;

    /// <summary>Maximum multipart body read duration enforced at the route/parser boundary.</summary>
    public int? MultipartBodyTimeoutSeconds { get; set; }

    /// <summary>Optional separate wall-clock bound for structural file inspection.</summary>
    public int? FileInspectionTimeoutSeconds { get; set; }
}

public sealed class TempSpoolOptions
{
    public string? RootPath { get; set; }

    public int AbandonedFileMaxAgeHours { get; set; } = 24;

    public int ReconciliationIntervalMinutes { get; set; } = 60;

    public int ReconcileIntervalSeconds { get; set; }

    public int MinimumAbandonedAgeSeconds { get; set; }

    /// <summary>Maximum abandoned directories examined per reconciliation cycle.</summary>
    public int MaxDirectoriesPerCycle { get; set; } = 100;

    /// <summary>Maximum directories deleted per cycle.</summary>
    public int MaxDeletionsPerCycle { get; set; } = 50;

    /// <summary>Maximum filesystem entries visited while deleting one abandoned directory.</summary>
    public int MaxDeleteEntriesPerDirectory { get; set; } = 256;

    /// <summary>Wall-clock bound for one temp-spool reconciliation cycle.</summary>
    public int? CycleTimeoutSeconds { get; set; }

    /// <summary>Distinguishes ledgers when several hosts share one spool volume.</summary>
    public string? InstanceId { get; set; }

    /// <summary>Ceiling on tracked spools; also the lock-slot range and registry file size.</summary>
    public int MaxTrackedSpools { get; set; } = 512;

    /// <summary>Ceiling on tracked spool files across all spools.</summary>
    public int MaxTrackedFiles { get; set; } = 2_048;

    /// <summary>Ceiling on tracked spool rows plus file rows.</summary>
    public int MaxTrackedEntries { get; set; } = 4_096;

    /// <summary>Ceiling on the sum of per-route reservations held by tracked spools.</summary>
    public long MaxReservedBytes { get; set; } = 8_000_000_000;

    /// <summary>Hard page ceiling for the ledger database file.</summary>
    public int SqliteMaxPageCount { get; set; } = 65_536;

    /// <summary>Volume headroom reserved for the write-ahead log on top of the free-space floor.</summary>
    public long WalHeadroomBytes { get; set; } = 64_000_000;

    /// <summary>Free-space floor below which the spool fails readiness instead of accepting uploads.</summary>
    public long MinFreeSpaceBytes { get; set; } = 1_000_000_000;

    /// <summary>Lifetime of a cleanup claim before another worker may take the spool.</summary>
    public int CleanupClaimTimeoutSeconds { get; set; } = 120;

    /// <summary>First retry delay applied after a failed cleanup attempt.</summary>
    public int CleanupBackoffBaseSeconds { get; set; } = 30;

    /// <summary>Upper bound for the exponential cleanup retry delay.</summary>
    public int CleanupBackoffMaxSeconds { get; set; } = 3_600;

    /// <summary>Maximum ledger rows claimed for cleanup in one cycle.</summary>
    public int MaxCleanupRowsPerCycle { get; set; } = 50;

    /// <summary>Maximum tracked file entries removed for one spool in one cycle.</summary>
    public int MaxFileEntriesPerSpoolPerCycle { get; set; } = 64;

    /// <summary>Wall-clock bound for one ledger cleanup cycle.</summary>
    public int CleanupCycleDeadlineSeconds { get; set; } = 120;

    /// <summary>Bound for waiting on a per-slot operating-system lock.</summary>
    public int LockAcquireTimeoutSeconds { get; set; } = 5;

    /// <summary>SQLite busy timeout applied to every ledger connection.</summary>
    public int BusyTimeoutMs { get; set; } = 5_000;

    /// <summary>Command timeout applied to every ledger statement.</summary>
    public int CommandTimeoutSeconds { get; set; } = 15;

    /// <summary>Write-ahead log truncation threshold.</summary>
    public long JournalSizeLimitBytes { get; set; } = 32_000_000;

    /// <summary>Pages accumulated in the write-ahead log before an automatic checkpoint.</summary>
    public int WalAutocheckpointPages { get; set; } = 256;
}

public sealed class AcceptanceOptions
{
    public int? DbTimeoutSeconds { get; set; }
}

public sealed class ReconciliationOptions
{
    public int QuarantineIntervalSeconds { get; set; } = 3600;

    public int MinimumOrphanAgeSeconds { get; set; } = 1800;

    /// <summary>Azure list page size hint (not a cycle examine cap).</summary>
    public int QuarantineBatchSize { get; set; } = 100;

    /// <summary>Hard maximum aged candidates examined per reconciliation cycle.</summary>
    public int MaxCandidatesPerCycle { get; set; } = 100;

    /// <summary>Hard maximum list pages consumed per reconciliation cycle.</summary>
    public int MaxPagesPerCycle { get; set; } = 10;

    /// <summary>Wall-clock bound for one quarantine reconciliation cycle.</summary>
    public int? CycleTimeoutSeconds { get; set; }
}
