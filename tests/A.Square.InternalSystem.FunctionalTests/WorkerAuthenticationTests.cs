using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class WorkerAuthenticationTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Internal_api_without_bearer_is_unauthorized_and_health_stays_anonymous()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live", cancellationToken)).StatusCode);

        var response = await client.PostAsJsonAsync(
            "/internal-api/v1/auth/verify-credentials",
            new { email = IdentityEmployeeSeeder.A2mbyEmail, password = IdentityEmployeeSeeder.A2mbyPassword },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(IdentityErrorCodes.Unauthorized, await ReadProblemTitleAsync(response, cancellationToken));
    }

    [Fact]
    public async Task Internal_api_with_seeded_worker_bearer_reaches_verify_credentials()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.WorkerSecret);

        var response = await client.PostAsJsonAsync(
            "/internal-api/v1/auth/verify-credentials",
            new { email = IdentityEmployeeSeeder.A2mbyEmail, password = IdentityEmployeeSeeder.A2mbyPassword },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var proof = document.RootElement.GetProperty("mfaPendingProof").GetString();
        Assert.False(string.IsNullOrWhiteSpace(proof));
        Assert.False(document.RootElement.TryGetProperty("employeeId", out _));
    }

    private static async Task<string?> ReadProblemTitleAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }
}
