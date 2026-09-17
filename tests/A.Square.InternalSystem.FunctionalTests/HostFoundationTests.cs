using System.Net;
using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.WebsiteIntegration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class HostFoundationTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Host_starts_and_live_and_ready_health_checks_succeed_with_postgresql()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live", cancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Readiness_fails_safely_when_postgresql_is_unavailable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var unavailableFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:InternalDatabase"] = "Host=127.0.0.1;Port=1;Database=unavailable;Username=none;Password=none;Timeout=1;Command Timeout=1",
                }));
        });
        using var client = unavailableFactory.CreateClient();
        var response = await client.GetAsync("/health/ready", cancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task No_business_routes_are_exposed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        foreach (var route in new[] { "/organization", "/employment", "/profiles", "/calendar", "/meeting-details" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route, cancellationToken)).StatusCode);
        }
    }

    [Fact]
    public async Task Default_identity_accessor_ignores_arbitrary_headers()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Employee-Id", Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add("X-Role", "CEO");
        _ = await client.GetAsync("/health/live", cancellationToken);

        using var scope = factory.Services.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IExternalRequestIdentityAccessor>();
        var identity = await accessor.ReadAsync(cancellationToken);
        Assert.False(identity.IsAuthenticated);
        Assert.Null(identity.Provider);
        Assert.Null(identity.SubjectId);
    }

    [Fact]
    public async Task Administration_committee_membership_uses_the_ratified_group_id()
    {
        var employeeId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var context = new CurrentEmployeeAuthorizationContext(
            employeeId,
            EmploymentStatus.Active.ToString(),
            FoundationReferenceData.Departments.ItSolutionsId,
            ImmutableArray.Create(new ActiveRoleGrant(
                "HeadOfDepartment",
                FoundationReferenceData.Departments.ItSolutionsId)),
            ImmutableArray.Create(new ActiveOrganizationalGroup(
                FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                "ADMINISTRATION_COMMITTEE")));
        var accessor = new MainCurrentActorAccessor(
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
            new StubIdentityAccessor(new ExternalRequestIdentity(
                true,
                "Entra",
                tenantId.ToString("D"),
                objectId.ToString("D"))),
            new StubEmployeeContextResolver(context));

        var actor = await accessor.GetCurrentAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(actor);
        Assert.True(actor!.IsAdministrationCommitteeMember);
    }

    [Fact]
    public void Chat_dependencies_fail_closed_until_persistence_is_explicitly_enabled()
    {
        using var scope = factory.Services.CreateScope();

        Assert.IsType<UnavailableChatRepository>(
            scope.ServiceProvider.GetRequiredService<IChatRepository>());
        Assert.IsType<UnavailableStaffDirectoryQuery>(
            scope.ServiceProvider.GetRequiredService<IStaffDirectoryQuery>());
        Assert.IsType<UnavailableChatParticipantDirectory>(
            scope.ServiceProvider.GetRequiredService<IChatParticipantDirectory>());
        Assert.IsType<UnavailableChatRealtimeMembership>(
            scope.ServiceProvider.GetRequiredService<IChatRealtimeMembership>());
        Assert.IsType<UnavailableChatRealtimeAudience>(
            scope.ServiceProvider.GetRequiredService<IChatRealtimeAudience>());
        Assert.IsType<UnavailableChatAttachmentService>(
            scope.ServiceProvider.GetRequiredService<IChatAttachmentService>());
    }

    [Fact]
    public void Chat_membership_roles_match_the_canonical_contract()
    {
        Assert.Equal(
            new[] { "Owner", "Administrator", "Member" },
            Enum.GetNames<ChatMembershipRole>());
    }

    [Fact]
    public void Chat_message_attachments_require_a_clean_scan_result()
    {
        Assert.True(ChatAttachmentRules.IsUsable(ChatAttachmentRules.CleanScanState));
        Assert.False(ChatAttachmentRules.IsUsable("PendingScan"));
        Assert.False(ChatAttachmentRules.IsUsable("SecurityRejected"));
        Assert.False(ChatAttachmentRules.IsUsable(null));
    }

    [Fact]
    public void Website_management_is_disabled_until_public_reconciliation_is_approved()
    {
        using var scope = factory.Services.CreateScope();

        var options = scope.ServiceProvider
            .GetRequiredService<IOptions<WebsiteApiOptions>>()
            .Value;

        Assert.False(options.ManagementEnabled);
    }

    private sealed class StubIdentityAccessor(ExternalRequestIdentity identity) : IExternalRequestIdentityAccessor
    {
        public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(identity);
    }

    private sealed class StubEmployeeContextResolver(CurrentEmployeeAuthorizationContext context) : ICurrentEmployeeContextResolver
    {
        public Task<CurrentEmployeeAuthorizationContext?> ResolveAsync(
            ExternalRequestIdentity externalIdentity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<CurrentEmployeeAuthorizationContext?>(context);
    }
}
