namespace A.Square.InternalSystem.Employment.Application;

public static class CompanyBootstrapConstants
{
    public const int ManifestSchemaVersion = 1;
    public const string WorkforceAdvisoryLockName = "a_square_company_workforce_bootstrap_v1";
    public const string DevSampleMarker = "[DEV-SAMPLE]";
    public const string DefaultDevelopmentDatabaseName = "a_square_internal_dev";
    public const string AllowedChangeSetHire = "Hire";
    public const string AllowedChangeSetActivate = "Activate";
}

public enum CompanyBootstrapMode
{
    ValidateOnly,
    DryRun,
    Apply,
}

public enum CompanyBootstrapOutcomeKind
{
    Success,
    ValidationFailed,
    DriftConflict,
    EnvironmentRefused,
    LockBusy,
    PartialCompletion,
    UnexpectedFailure,
}

public sealed record CompanyBootstrapIssue(string Path, string Message);

public sealed record CompanyBootstrapResult(
    CompanyBootstrapOutcomeKind Outcome,
    string Summary,
    int CreatedCount,
    int MatchedCount,
    int FailedCount,
    IReadOnlyList<CompanyBootstrapIssue> Issues)
{
    public static CompanyBootstrapResult Success(string summary, int created, int matched) =>
        new(CompanyBootstrapOutcomeKind.Success, summary, created, matched, 0, []);

    public static CompanyBootstrapResult Validation(IReadOnlyList<CompanyBootstrapIssue> issues) =>
        new(CompanyBootstrapOutcomeKind.ValidationFailed, "Manifest validation failed.", 0, 0, issues.Count, issues);

    public static CompanyBootstrapResult Drift(IReadOnlyList<CompanyBootstrapIssue> issues) =>
        new(CompanyBootstrapOutcomeKind.DriftConflict, "Authoritative data drifted from the manifest.", 0, 0, issues.Count, issues);

    public static CompanyBootstrapResult Refused(string summary) =>
        new(CompanyBootstrapOutcomeKind.EnvironmentRefused, summary, 0, 0, 1, [new("environment", summary)]);

    public static CompanyBootstrapResult LockBusy() =>
        new(CompanyBootstrapOutcomeKind.LockBusy, "Workforce bootstrap advisory lock was not acquired.", 0, 0, 1,
            [new("lock", "pg_try_advisory_xact_lock was not acquired.")]);

    public static CompanyBootstrapResult Partial(string summary, int created, int matched, int failed, IReadOnlyList<CompanyBootstrapIssue> issues) =>
        new(CompanyBootstrapOutcomeKind.PartialCompletion, summary, created, matched, failed, issues);

    public static CompanyBootstrapResult Unexpected(string summary) =>
        new(CompanyBootstrapOutcomeKind.UnexpectedFailure, summary, 0, 0, 1, [new("unexpected", summary)]);
}

public interface ICompanyWorkforceBootstrapService
{
    Task<CompanyBootstrapResult> ExecuteAsync(
        CompanyManifest manifest,
        CompanyBootstrapMode mode,
        CancellationToken cancellationToken = default);
}

public interface ICompanyIdentityLinkBootstrapService
{
    Task<CompanyBootstrapResult> ExecuteAsync(
        CompanyManifest manifest,
        CompanyBootstrapMode mode,
        CancellationToken cancellationToken = default);
}

public interface IDevelopmentSampleDataService
{
    Task<CompanyBootstrapResult> SeedAsync(CancellationToken cancellationToken = default);
}
