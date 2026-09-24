using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;
using A.Square.InternalSystem.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class MachineClientAuthenticationTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Machine_identity_worker_authenticates_a_seeded_machine_client_and_response_has_no_scopes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        const string clientId = "http-flow-client";
        const string secret = "http-flow-secret";
        await SeedMachineClientAsync(clientId, secret, cancellationToken);

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MachineIdentityWorkerSecret);
        client.DefaultRequestHeaders.Add("X-Client-Id", clientId);
        client.DefaultRequestHeaders.Add("X-Client-Secret", secret);

        var response = await client.PostAsync(
            "/internal-api/v1/machine-clients/authenticate",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(clientId, document.RootElement.GetProperty("clientId").GetString());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("machineClientId").GetString()));
        Assert.False(document.RootElement.TryGetProperty("scopes", out _));
    }

    [Fact]
    public async Task Machine_identity_worker_authenticate_returns_unauthorized_for_missing_or_wrong_headers()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        const string clientId = "http-missing-header-client";
        const string secret = "http-missing-header-secret";
        await SeedMachineClientAsync(clientId, secret, cancellationToken);

        using var missingSecretClient = factory.CreateClient();
        missingSecretClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MachineIdentityWorkerSecret);
        missingSecretClient.DefaultRequestHeaders.Add("X-Client-Id", clientId);
        var missingSecret = await missingSecretClient.PostAsync(
            "/internal-api/v1/machine-clients/authenticate",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, missingSecret.StatusCode);

        using var wrongSecretClient = factory.CreateClient();
        wrongSecretClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MachineIdentityWorkerSecret);
        wrongSecretClient.DefaultRequestHeaders.Add("X-Client-Id", clientId);
        wrongSecretClient.DefaultRequestHeaders.Add("X-Client-Secret", "the-wrong-secret");
        var wrongSecret = await wrongSecretClient.PostAsync(
            "/internal-api/v1/machine-clients/authenticate",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongSecret.StatusCode);
        Assert.Equal(IdentityErrorCodes.InvalidCredentials, await ReadProblemTitleAsync(wrongSecret, cancellationToken));
    }

    [Fact]
    public async Task Only_the_machine_identity_worker_may_call_machine_clients_routes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);

        using var identityClient = factory.CreateClient();
        identityClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.WorkerSecret);
        var identityForbidden = await identityClient.PostAsync(
            "/internal-api/v1/machine-clients/authenticate",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, identityForbidden.StatusCode);
        Assert.Equal(IdentityErrorCodes.Forbidden, await ReadProblemTitleAsync(identityForbidden, cancellationToken));

        using var mfaClient = factory.CreateClient();
        mfaClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MfaWorkerSecret);
        var mfaForbidden = await mfaClient.PostAsync(
            "/internal-api/v1/machine-clients/authenticate",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, mfaForbidden.StatusCode);
        Assert.Equal(IdentityErrorCodes.Forbidden, await ReadProblemTitleAsync(mfaForbidden, cancellationToken));
    }

    [Fact]
    public async Task Machine_identity_worker_cannot_call_human_or_mfa_routes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MachineIdentityWorkerSecret);

        var forbiddenAuth = await client.PostAsync(
            "/internal-api/v1/auth/verify-credentials",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAuth.StatusCode);
        Assert.Equal(IdentityErrorCodes.Forbidden, await ReadProblemTitleAsync(forbiddenAuth, cancellationToken));

        var forbiddenMfa = await client.PostAsync(
            "/internal-api/v1/mfa/enrollment/validate",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenMfa.StatusCode);
        Assert.Equal(IdentityErrorCodes.Forbidden, await ReadProblemTitleAsync(forbiddenMfa, cancellationToken));

        var allowed = await client.PostAsync(
            "/internal-api/v1/machine-clients/authenticate",
            content: null,
            cancellationToken);
        Assert.NotEqual(HttpStatusCode.Forbidden, allowed.StatusCode);
    }

    private async Task SeedMachineClientAsync(string clientId, string secret, CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IMachineClientSecretHasher>();
        var now = DateTimeOffset.UtcNow;
        var machineClientId = Guid.NewGuid();
        database.Set<MachineClient>().Add(new MachineClient
        {
            Id = machineClientId,
            ClientId = clientId,
            Name = "HTTP Flow Client",
            Status = MachineClientStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        });
        database.Set<MachineClientCredential>().Add(new MachineClientCredential
        {
            Id = Guid.NewGuid(),
            MachineClientId = machineClientId,
            SecretHash = hasher.Hash(secret),
            CreatedAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
    }

    private static async Task<string?> ReadProblemTitleAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }
}
