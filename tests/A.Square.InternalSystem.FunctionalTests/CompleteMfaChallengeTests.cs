using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Identity.Domain.Sessions;
using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class CompleteMfaChallengeTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Pending_proof_validation_endpoint_reports_valid_unknown_and_consumed_proofs()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var seeded = await SeedEnrolledEmployeeAsync("pending-proof-validate@a-square.org", now, cancellationToken);

        string proof;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
        }

        using var mfaClient = factory.CreateClient();
        mfaClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MfaWorkerSecret);
        const string validateRoute = "/internal-api/v1/mfa/pending-proofs/validate";

        var valid = await mfaClient.PostAsJsonAsync(validateRoute, new { mfaPendingProof = proof }, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        using (var document = JsonDocument.Parse(await valid.Content.ReadAsStringAsync(cancellationToken)))
        {
            var expiresAt = document.RootElement.GetProperty("expiresAtUnixSeconds").GetInt64();
            Assert.InRange(expiresAt, now.ToUnixTimeSeconds(), now.Add(IdentityDurations.MfaChallenge).ToUnixTimeSeconds() + 5);
        }

        // Validation is read-only: it can be asked repeatedly without using the proof up.
        Assert.Equal(
            HttpStatusCode.OK,
            (await mfaClient.PostAsJsonAsync(validateRoute, new { mfaPendingProof = proof }, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await mfaClient.PostAsJsonAsync(validateRoute, new { mfaPendingProof = "made-up" }, cancellationToken)).StatusCode);

        using var anonymous = factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync(validateRoute, new { mfaPendingProof = proof }, cancellationToken)).StatusCode);

        var complete = await mfaClient.PostAsJsonAsync(
            "/internal-api/v1/mfa/challenges/complete",
            new { mfaPendingProof = proof, code = ComputeTotp(seeded.Secret, now) },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await mfaClient.PostAsJsonAsync(validateRoute, new { mfaPendingProof = proof }, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await mfaClient.PostAsJsonAsync(
                "/internal-api/v1/mfa/challenges/complete",
                new { mfaPendingProof = proof, code = ComputeTotp(seeded.Secret, now) },
                cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Mfa_worker_completes_challenge_and_browser_session_can_read_me()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var seeded = await SeedEnrolledEmployeeAsync("challenge-http@a-square.org", now, cancellationToken);

        string proof;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
        }

        using var mfaClient = factory.CreateClient();
        mfaClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MfaWorkerSecret);

        var complete = await mfaClient.PostAsJsonAsync(
            "/internal-api/v1/mfa/challenges/complete",
            new { mfaPendingProof = proof, code = ComputeTotp(seeded.Secret, now) },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        using var document = JsonDocument.Parse(await complete.Content.ReadAsStringAsync(cancellationToken));
        Assert.False(document.RootElement.TryGetProperty("employeeId", out _));
        var sessionId = document.RootElement.GetProperty("sessionId").GetGuid();
        var refreshToken = document.RootElement.GetProperty("refreshToken").GetString();
        var accessToken = document.RootElement.GetProperty("accessToken").GetString();
        Assert.NotEqual(Guid.Empty, sessionId);
        Assert.False(string.IsNullOrWhiteSpace(refreshToken));
        Assert.False(string.IsNullOrWhiteSpace(accessToken));

        // D-028 / D-035: the JWT `sub` is employees.id, the same id Organization owns and every Identity table references.
        var claims = JsonDocument.Parse(Base64UrlDecode(accessToken!.Split('.')[1]));
        Assert.Equal(seeded.EmployeeId.ToString(), claims.RootElement.GetProperty("sub").GetString());
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>().Employees
                .AnyAsync(employee => employee.Id == seeded.EmployeeId, cancellationToken));
        }

        // Outside Development the session cookies are Secure, so a cookie-keeping client must talk https.
        using var browser = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        });
        var establish = await browser.PostAsJsonAsync(
            "/api/v1/session/establish",
            new { accessToken, refreshToken },
            cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, establish.StatusCode);

        var me = await browser.GetAsync("/api/v1/me", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var meDocument = JsonDocument.Parse(await me.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(seeded.EmployeeId, meDocument.RootElement.GetProperty("employeeId").GetGuid());
        Assert.Equal("challenge-http@a-square.org", meDocument.RootElement.GetProperty("email").GetString());
        Assert.Equal("Challenge", meDocument.RootElement.GetProperty("firstName").GetString());
        Assert.Equal("User", meDocument.RootElement.GetProperty("lastName").GetString());
        Assert.Equal("Active", meDocument.RootElement.GetProperty("status").GetString());
    }

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + ((4 - padded.Length % 4) % 4), '=');
        return Convert.FromBase64String(padded);
    }

    [Fact]
    public async Task Browser_logout_revokes_session_and_me_becomes_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var seeded = await SeedEnrolledEmployeeAsync("logout-http@a-square.org", now, cancellationToken);

        string proof;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
        }

        using var mfaClient = factory.CreateClient();
        mfaClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.MfaWorkerSecret);

        var complete = await mfaClient.PostAsJsonAsync(
            "/internal-api/v1/mfa/challenges/complete",
            new { mfaPendingProof = proof, code = ComputeTotp(seeded.Secret, now) },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        using var document = JsonDocument.Parse(await complete.Content.ReadAsStringAsync(cancellationToken));
        var sessionId = document.RootElement.GetProperty("sessionId").GetGuid();
        var refreshToken = document.RootElement.GetProperty("refreshToken").GetString();
        var accessToken = document.RootElement.GetProperty("accessToken").GetString();

        // Outside Development the session cookies are Secure, so a cookie-keeping client must talk https.
        using var browser = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        });
        var establish = await browser.PostAsJsonAsync(
            "/api/v1/session/establish",
            new { accessToken, refreshToken },
            cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, establish.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/v1/me", cancellationToken)).StatusCode);

        var logout = await browser.PostAsync("/api/v1/session/logout", content: null, cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/v1/me", cancellationToken)).StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var session = await database.Set<EmployeeSession>().SingleAsync(
                candidate => candidate.Id == sessionId,
                cancellationToken);
            Assert.NotNull(session.RevokedAt);
        }
    }

    [Fact]
    public async Task Browser_logout_without_cookies_is_no_content()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        var response = await client.PostAsync("/api/v1/session/logout", content: null, cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Identity_worker_cannot_complete_mfa_challenge()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            InternalSystemWebApplicationFactory.WorkerSecret);

        var response = await client.PostAsJsonAsync(
            "/internal-api/v1/mfa/challenges/complete",
            new { mfaPendingProof = "not-a-proof", code = "123456" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(IdentityErrorCodes.Forbidden, await ReadProblemTitleAsync(response, cancellationToken));
    }

    [Fact]
    public async Task Me_without_session_is_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/v1/me", cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<SeededChallengeEmployee> SeedEnrolledEmployeeAsync(
        string email,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var totp = scope.ServiceProvider.GetRequiredService<ITotpProvider>();
        var protector = scope.ServiceProvider.GetRequiredService<IMfaSecretProtector>();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var secret = totp.CreateSecret();
        var employeeId = Guid.NewGuid();
        database.Set<Employee>().Add(new Employee
        {
            Id = employeeId,
            EmployeeNumber = employeeId.ToString("N")[..16],
            Username = $"test-{employeeId:N}",
            DisplayName = "Challenge User",
            WorkEmail = email,
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        database.Set<EmployeeCredential>().Add(new EmployeeCredential
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            PasswordHash = "seeded-password-hash",
            AuthenticationVersion = 1,
            MfaEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        });
        database.Set<MfaMethod>().Add(new MfaMethod
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            MethodType = MfaMethodType.Totp,
            ProtectedSecret = protector.Protect(secret),
            IsVerified = true,
            CreatedAt = now,
            VerifiedAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
        return new SeededChallengeEmployee(employeeId, secret);
    }

    private static string ComputeTotp(byte[] secret, DateTimeOffset now)
    {
        var timestep = now.ToUnixTimeSeconds() / 30;
        Span<byte> counter = stackalloc byte[8];
        BitConverter.TryWriteBytes(counter, timestep);
        if (BitConverter.IsLittleEndian)
        {
            counter.Reverse();
        }

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(secret, counter, hash);
        var offset = hash[19] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private static async Task<string?> ReadProblemTitleAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }

    private sealed record SeededChallengeEmployee(Guid EmployeeId, byte[] Secret);
}
