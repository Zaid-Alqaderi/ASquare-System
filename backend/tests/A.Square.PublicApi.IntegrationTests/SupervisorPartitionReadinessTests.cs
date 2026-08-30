using System.Net;
using System.Text.Json;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SupervisorPartitionReadinessTests
{
    private readonly PostgreSqlFixture _fixture;

    public SupervisorPartitionReadinessTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Acceptance_saturation_fails_submission_settings_and_routes()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Supervisor:MaxAcceptanceSessions"] = "1",
                    ["Submissions:Supervisor:MaxReconciliationSessions"] = "4",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, "wp13-sat-accept");
        var supervisor = harness.Factory.Services.GetRequiredService<ISubmissionCleanupSupervisor>();
        await using var held = await supervisor.ReserveAcceptanceAsync(CancellationToken.None);

        using var settings = await harness.Client.GetAsync("/api/v1/submission-settings");
        Assert.Equal(HttpStatusCode.OK, settings.StatusCode);
        using var document = JsonDocument.Parse(await settings.Content.ReadAsStringAsync());
        Assert.False(document.RootElement.GetProperty("careerApplications").GetProperty("enabled").GetBoolean());
        Assert.False(document.RootElement.GetProperty("serviceRequests").GetProperty("enabled").GetBoolean());

        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            "wp13-sat-accept",
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        held.Release();
        using var recovered = await harness.Client.GetAsync("/api/v1/submission-settings");
        using var recoveredDocument = JsonDocument.Parse(await recovered.Content.ReadAsStringAsync());
        Assert.True(
            recoveredDocument.RootElement.GetProperty("careerApplications").GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public async Task Reconciliation_saturation_does_not_fail_acceptance_and_fails_recon_health()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Supervisor:MaxAcceptanceSessions"] = "4",
                    ["Submissions:Supervisor:MaxReconciliationSessions"] = "1",
                },
            });
        var supervisor = harness.Factory.Services.GetRequiredService<ISubmissionCleanupSupervisor>();
        await using var held = await supervisor.ReserveReconciliationAsync(CancellationToken.None);

        using var settings = await harness.Client.GetAsync("/api/v1/submission-settings");
        using var document = JsonDocument.Parse(await settings.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.GetProperty("careerApplications").GetProperty("enabled").GetBoolean());
        Assert.True(supervisor.IsReconciliationSaturated);
        Assert.False(supervisor.IsAcceptanceSaturated);

        var health = new QuarantineReconciliationHealthCheck(supervisor);
        var result = await health.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        Assert.Equal(HealthStatus.Unhealthy, result.Status);

        held.Release();
        Assert.False(supervisor.IsReconciliationSaturated);
        result = await health.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task Acceptance_cannot_consume_reconciliation_capacity()
    {
        var options = new SubmissionsOptions
        {
            Supervisor =
            {
                MaxAcceptanceSessions = 1,
                MaxReconciliationSessions = 1,
                SafetyMargin = 1,
            },
        };
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        var supervisor = provider.GetRequiredService<ISubmissionCleanupSupervisor>();

        await using var first = await supervisor.ReserveAcceptanceAsync(CancellationToken.None);
        await Assert.ThrowsAsync<SubmissionException>(async () =>
            await supervisor.ReserveAcceptanceAsync(CancellationToken.None));
        Assert.True(supervisor.IsAcceptanceSaturated);
        Assert.False(supervisor.IsReconciliationSaturated);

        await using var recon = await supervisor.ReserveReconciliationAsync(CancellationToken.None);
        Assert.True(supervisor.IsReconciliationSaturated);
        recon.Release();
        Assert.False(supervisor.IsReconciliationSaturated);
        first.Release();
    }
}
