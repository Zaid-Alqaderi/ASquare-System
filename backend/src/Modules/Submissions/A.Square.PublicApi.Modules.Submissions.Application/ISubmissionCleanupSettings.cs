namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface ISubmissionCleanupSettings
{
    TimeSpan MultipartBodyTimeout { get; }

    TimeSpan FileInspectionTimeout { get; }

    TimeSpan BlobStageTimeout { get; }

    TimeSpan BlobExistenceTimeout { get; }

    TimeSpan BlobLeaseAcquireTimeout { get; }

    TimeSpan BlobLeaseReleaseTimeout { get; }

    TimeSpan BlobCompensationDeleteTimeout { get; }

    TimeSpan DatabaseAcceptanceTimeout { get; }

    TimeSpan AmbiguousOutcomeResolutionTimeout { get; }

    TimeSpan QuarantineReconciliationCycleTimeout { get; }

    TimeSpan TempSpoolReconciliationCycleTimeout { get; }
}
