using A.Square.PublicApi.Modules.Submissions.Infrastructure;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class SubmissionsDeadlineCalculatorTests
{
    [Fact]
    public void Orphan_age_must_exceed_every_enforced_post_stage_deadline_plus_margin()
    {
        var options = CreateBaselineOptions();
        options.Blob.StageTimeoutSeconds = 10;
        options.Acceptance.DbTimeoutSeconds = 20;
        options.Blob.DeleteTimeoutSeconds = 30;
        options.Reconciliation.CycleTimeoutSeconds = 40;
        options.Reconciliation.MinimumOrphanAgeSeconds = 10 + 20 + 30 + 40 + 59;

        Assert.False(SubmissionsDeadlineCalculator.OrphanAgeIsValid(options));

        options.Reconciliation.MinimumOrphanAgeSeconds =
            10 + 20 + 30 + 40 + SubmissionsDeadlineCalculator.MinimumOrphanSafetyMarginSeconds;
        Assert.True(SubmissionsDeadlineCalculator.OrphanAgeIsValid(options));
        Assert.Equal(
            10 + 20 + 30 + 40,
            SubmissionsDeadlineCalculator.ComputeMaxInFlightSeconds(options));
    }

    [Fact]
    public void Multipart_and_database_deadline_defaults_are_positive_enforced_values()
    {
        var options = CreateBaselineOptions();
        Assert.True(SubmissionsDeadlineCalculator.DefaultMultipartBodyTimeoutSeconds > 0);
        Assert.True(SubmissionsDeadlineCalculator.DefaultDbAcceptanceTimeoutSeconds > 0);
        Assert.True(SubmissionsDeadlineCalculator.DefaultFileInspectionTimeoutSeconds > 0);
        Assert.True(SubmissionsDeadlineCalculator.DefaultBlobStageTimeoutSeconds > 0);
        Assert.True(SubmissionsDeadlineCalculator.DefaultBlobDeleteTimeoutSeconds > 0);
        Assert.True(SubmissionsDeadlineCalculator.DefaultQuarantineCycleTimeoutSeconds > 0);
        Assert.True(SubmissionsDeadlineCalculator.DefaultTempSpoolCycleTimeoutSeconds > 0);

        options.Multipart.MultipartBodyTimeoutSeconds = 7;
        options.Multipart.FileInspectionTimeoutSeconds = 11;
        options.Acceptance.DbTimeoutSeconds = 9;
        Assert.Equal(
            7 + 11 + SubmissionsDeadlineCalculator.ComputeMaxInFlightSeconds(options),
            SubmissionsDeadlineCalculator.ComputeMaxRequestPipelineSeconds(options));
        Assert.Equal(9, options.Acceptance.DbTimeoutSeconds);
        Assert.Equal(7, options.Multipart.MultipartBodyTimeoutSeconds);
    }

    [Fact]
    public void Abandoned_spool_age_rejects_values_below_full_pipeline_plus_margin()
    {
        var options = CreateBaselineOptions();
        options.Multipart.MultipartBodyTimeoutSeconds = 5;
        options.Multipart.FileInspectionTimeoutSeconds = 5;
        options.Blob.StageTimeoutSeconds = 5;
        options.Acceptance.DbTimeoutSeconds = 5;
        options.Blob.DeleteTimeoutSeconds = 5;
        options.Reconciliation.CycleTimeoutSeconds = 5;
        options.TempSpool.MinimumAbandonedAgeSeconds = 10;

        Assert.False(SubmissionsDeadlineCalculator.AbandonedAgeIsValid(options));

        options.TempSpool.MinimumAbandonedAgeSeconds =
            SubmissionsDeadlineCalculator.ComputeMaxRequestPipelineSeconds(options)
            + SubmissionsDeadlineCalculator.MinimumOrphanSafetyMarginSeconds;
        Assert.True(SubmissionsDeadlineCalculator.AbandonedAgeIsValid(options));
    }

    private static SubmissionsOptions CreateBaselineOptions() =>
        new()
        {
            Multipart =
            {
                MultipartBodyTimeoutSeconds = 30,
                FileInspectionTimeoutSeconds = 10,
                MaxInFlightRequestBodySeconds = 30,
            },
            Blob =
            {
                StageTimeoutSeconds = 30,
                DeleteTimeoutSeconds = 30,
            },
            Acceptance = { DbTimeoutSeconds = 30 },
            Reconciliation =
            {
                CycleTimeoutSeconds = 30,
                MinimumOrphanAgeSeconds = 0,
            },
            TempSpool =
            {
                CycleTimeoutSeconds = 30,
                MinimumAbandonedAgeSeconds = 0,
            },
        };
}
