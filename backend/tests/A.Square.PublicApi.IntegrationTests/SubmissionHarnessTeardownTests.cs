using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using System.Reflection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionHarnessTeardownTests
{
    private readonly PostgreSqlFixture _fixture;

    public SubmissionHarnessTeardownTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Harness_disposal_removes_exact_spool_root_after_host_shutdown()
    {
        string root;
        await using (var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString))
        {
            root = harness.Factory.HarnessSpoolRoot;
            Assert.True(Directory.Exists(root));
            Assert.Contains(Path.DirectorySeparatorChar + "asq-harness-", root, StringComparison.OrdinalIgnoreCase);
            using var settings = await harness.Client.GetAsync("/api/v1/submission-settings");
            Assert.True(settings.IsSuccessStatusCode);
        }

        Assert.False(Directory.Exists(root), $"Harness root must be deleted after disposal: {root}");
    }

    [Fact]
    public async Task Two_harnesses_clean_only_their_own_roots()
    {
        string firstRoot;
        string secondRoot;
        await using (var first = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString))
        await using (var second = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString))
        {
            firstRoot = first.Factory.HarnessSpoolRoot;
            secondRoot = second.Factory.HarnessSpoolRoot;
            Assert.NotEqual(firstRoot, secondRoot);
            Assert.True(Directory.Exists(firstRoot));
            Assert.True(Directory.Exists(secondRoot));
        }

        Assert.False(Directory.Exists(firstRoot));
        Assert.False(Directory.Exists(secondRoot));
    }

    [WindowsFact]
    public async Task Open_handle_in_harness_root_fails_teardown_visibly()
    {
        var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var root = harness.Factory.HarnessSpoolRoot;
        var blockerPath = Path.Combine(root, "blocker.bin");
        await using var blocker = new FileStream(
            blockerPath,
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None);
        blocker.WriteByte(1);
        blocker.Flush();

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () => await harness.DisposeAsync());
        Assert.Contains(root, failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(Directory.Exists(root));

        await blocker.DisposeAsync();
        for (var attempt = 0; attempt < 8 && Directory.Exists(root); attempt++)
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
                await Task.Delay(50);
            }
        }
    }

    [Fact]
    public async Task Harness_disposal_after_recon_delete_cancellation_removes_exact_spool_root()
    {
        string root;
        await using (var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { EnableBlobEnumeration = true }))
        {
            root = harness.Factory.HarnessSpoolRoot;
            const string storageKey = "harness-recon-delete-cancel";
            await harness.BlobSpy.StageKnownKeyAsync(storageKey);
            harness.BlobSpy.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));
            harness.BlobSpy.DeleteDelay = TimeSpan.FromSeconds(30);

            var recon = CleanupSupervisorTestRegistration.CreateReconciliationService(
                harness.BlobSpy,
                harness.Factory.Services,
                new SubmissionsOptions
                {
                    Blob =
                    {
                        ServiceUri = "https://example.blob.core.windows.net",
                        ContainerName = AzureQuarantineBlobStorage.ContainerName,
                        UseDevelopmentEmulator = true,
                        DeleteTimeoutSeconds = 1,
                    },
                    Multipart =
                    {
                        MultipartBodyTimeoutSeconds = 30,
                        MaxInFlightRequestBodySeconds = 30,
                    },
                    Acceptance = { DbTimeoutSeconds = 10 },
                    Reconciliation =
                    {
                        MinimumOrphanAgeSeconds = 900,
                        QuarantineBatchSize = 100,
                        MaxCandidatesPerCycle = 100,
                        MaxPagesPerCycle = 10,
                        CycleTimeoutSeconds = 2,
                    },
                });

            await InvokeReconciliationCycleAsync(recon);
            Assert.True(harness.BlobSpy.HasActiveLease(storageKey));
        }

        Assert.False(Directory.Exists(root), $"Harness root must be deleted after recon cancellation: {root}");
    }

    [Fact]
    public async Task Harness_root_setup_does_not_bypass_production_enablement_switches()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                CareerEnabled = false,
                ServiceEnabled = false,
            });
        using var settings = await harness.Client.GetAsync("/api/v1/submission-settings");
        Assert.True(settings.IsSuccessStatusCode);
        using var document = System.Text.Json.JsonDocument.Parse(await settings.Content.ReadAsStringAsync());
        Assert.False(document.RootElement.GetProperty("careerApplications").GetProperty("enabled").GetBoolean());
        Assert.False(document.RootElement.GetProperty("serviceRequests").GetProperty("enabled").GetBoolean());
    }

    private static async Task InvokeReconciliationCycleAsync(QuarantineBlobReconciliationHostedService service)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        await (Task)method.Invoke(service, [CancellationToken.None])!;
    }
}
