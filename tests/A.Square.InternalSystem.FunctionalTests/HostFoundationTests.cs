using System.Net;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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
                    [MfaPendingProof.PrivateKeyConfigurationKey] =
                        SignedProofTests.CreatePrivateKeyPem(),
                    [MachineClientSecretPepper.ConfigurationKey] =
                        InternalSystemWebApplicationFactory.MachineClientSecretPepperValue,
                    [DataProtectionCertificate.PathConfigurationKey] =
                        InternalSystemWebApplicationFactory.CreateDataProtectionTestCertificateFile(),
                    [DataProtectionCertificate.PasswordConfigurationKey] =
                        InternalSystemWebApplicationFactory.DataProtectionCertificatePassword,
                    ["Resend:ApiKey"] = "functional-test-resend-api-key",
                    ["Resend:FromEmail"] = "noreply@a-square.org",
                    ["Resend:FromName"] = "A Square Tests",
                    ["TestIntake:Careers"] = "false",
                    ["TestIntake:ServiceRequests"] = "false",
                    ["TestIntake:MeetingBookings"] = "false",
                    ["Submissions:Workers:Enabled"] = "false",
                    ["FileStorage:ContainerName"] = "internal-files",
                    ["FileStorage:BackblazeB2:KeyId"] = "functional-test-key-id",
                    ["FileStorage:BackblazeB2:ApplicationKey"] = "functional-test-application-key",
                    ["FileStorage:BackblazeB2:BucketName"] = "functional-test-bucket",
                    ["FileStorage:BackblazeB2:Endpoint"] = "s3.us-west-002.backblazeb2.com",
                    ["FileStorage:BackblazeB2:Region"] = "us-west-002",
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

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);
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
}

public sealed class ChatDefaultConfigurationTests
{
    [Fact]
    public void Committed_configuration_enables_chat_and_attachments_by_default()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        Assert.True(configuration.GetValue<bool>("Chat:Persistence:Enabled"));
        Assert.Equal(25 * 1024 * 1024, configuration.GetValue<long>("Chat:Attachments:MaxBytes"));
    }
}
