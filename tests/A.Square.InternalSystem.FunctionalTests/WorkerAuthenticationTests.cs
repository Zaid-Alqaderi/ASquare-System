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

    [Fact]
    public async Task Unauthenticated_onboarding_api_is_not_exposed_outside_development()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/employees", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync(
                "/api/v1/employees",
                new { email = "bypass@a-square.org", firstName = "Bypass", lastName = "Worker", departmentId = (Guid?)null },
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync($"/api/v1/activation/{Guid.NewGuid()}", new { }, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync(
                "/api/v1/mfa/challenges/complete",
                new { challengeId = Guid.NewGuid(), code = "000000" },
                cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Identity_worker_cannot_call_mfa_enrollment_and_mfa_worker_cannot_call_auth()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);

        using var identityClient = factory.CreateClient();
        identityClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.WorkerSecret);
        var identityForbidden = await identityClient.PostAsJsonAsync(
            "/internal-api/v1/mfa/enrollment/validate",
            new { token = "not-a-real-token" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, identityForbidden.StatusCode);
        Assert.Equal(IdentityErrorCodes.Forbidden, await ReadProblemTitleAsync(identityForbidden, cancellationToken));

        using var mfaClient = factory.CreateClient();
        mfaClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MfaWorkerSecret);
        var mfaForbidden = await mfaClient.PostAsJsonAsync(
            "/internal-api/v1/auth/verify-credentials",
            new { email = IdentityEmployeeSeeder.A2mbyEmail, password = IdentityEmployeeSeeder.A2mbyPassword },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, mfaForbidden.StatusCode);
        Assert.Equal(IdentityErrorCodes.Forbidden, await ReadProblemTitleAsync(mfaForbidden, cancellationToken));

        var mfaAllowed = await mfaClient.PostAsJsonAsync(
            "/internal-api/v1/mfa/enrollment/validate",
            new { token = "not-a-real-token" },
            cancellationToken);
        Assert.NotEqual(HttpStatusCode.Unauthorized, mfaAllowed.StatusCode);
        Assert.NotEqual(HttpStatusCode.Forbidden, mfaAllowed.StatusCode);

        var challengeAllowed = await mfaClient.PostAsJsonAsync(
            "/internal-api/v1/mfa/challenges/complete",
            new { mfaPendingProof = "not-a-proof", code = "123456" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, challengeAllowed.StatusCode);
        Assert.Equal(IdentityErrorCodes.Unauthorized, await ReadProblemTitleAsync(challengeAllowed, cancellationToken));
        Assert.Equal(
            "The MFA pending proof is invalid.",
            await ReadProblemDetailAsync(challengeAllowed, cancellationToken));
    }

    [Fact]
    public async Task Rotate_worker_secret_returns_new_secret_and_accepts_both_during_overlap()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.WorkerSecret);

        var rotate = await client.PostAsJsonAsync("/internal-api/v1/workers/rotate", new { }, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, rotate.StatusCode);
        using var document = JsonDocument.Parse(await rotate.Content.ReadAsStringAsync(cancellationToken));
        var rotated = document.RootElement.GetProperty("newSecret").GetString();
        Assert.False(string.IsNullOrWhiteSpace(rotated));
        Assert.NotEqual(InternalSystemWebApplicationFactory.WorkerSecret, rotated);

        var stillValid = await client.PostAsJsonAsync(
            "/internal-api/v1/auth/verify-credentials",
            new { email = IdentityEmployeeSeeder.A2mbyEmail, password = IdentityEmployeeSeeder.A2mbyPassword },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, stillValid.StatusCode);

        using var rotatedClient = factory.CreateClient();
        rotatedClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", rotated);
        var rotatedValid = await rotatedClient.PostAsJsonAsync(
            "/internal-api/v1/auth/verify-credentials",
            new { email = IdentityEmployeeSeeder.A2mbyEmail, password = IdentityEmployeeSeeder.A2mbyPassword },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, rotatedValid.StatusCode);
    }

    private static async Task<string?> ReadProblemTitleAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }

    private static async Task<string?> ReadProblemDetailAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
    }
}
