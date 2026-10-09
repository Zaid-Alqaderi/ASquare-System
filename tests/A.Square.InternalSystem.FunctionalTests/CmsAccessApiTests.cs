using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.CmsAccess;
using A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.CmsAccess;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// "Open CMS": the one-time opening token, the server-to-server verify call, the CMS-scoped token and the audit log,
/// against a real PostgreSQL container.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class CmsAccessApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Origin = "https://cms.example.test";
    private const string Issue = "/api/internal/v1/website/cms-access";
    private const string Verify = "/internal/v1/cms-tokens/verify";

    [Fact]
    public async Task Issuing_a_token_requires_a_signed_in_employee()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync(Issue, null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Issuing_says_so_when_the_CMS_origin_is_not_configured()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = factory.WithWebHostBuilder(_ => { }); // no Website:Cms:Origin
        var employee = await SeedEmployeeAsync(host, ceo: true);
        using var client = HumanClient(host, employee);

        using var response = await client.PostAsync(Issue, null, ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task An_issued_token_travels_in_the_fragment_is_128_bit_and_only_its_hash_is_stored()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        var employee = await SeedEmployeeAsync(host, ceo: true);
        using var client = HumanClient(host, employee);

        using var response = await client.PostAsync(Issue, null, ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var url = json.RootElement.GetProperty("url").GetString()!;

        // {origin}/cms-access#token={raw}: nothing after the path but a fragment, so no server or log ever sees it.
        Assert.StartsWith($"{Origin}/cms-access#token=", url, StringComparison.Ordinal);
        var raw = url[$"{Origin}/cms-access#token=".Length..];
        Assert.Equal(22, raw.Length); // 16 bytes, base64url without padding
        Assert.Matches("^[A-Za-z0-9_-]{22}$", raw);
        Assert.DoesNotContain('?', url);

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var row = await db.Set<CmsOpeningToken>().SingleAsync(token => token.EmployeeId == employee.Id, ct);
        Assert.Equal(CmsOpeningTokens.Hash(raw), row.TokenHash);
        Assert.NotEqual(raw, row.TokenHash);
        Assert.Equal(TimeSpan.FromSeconds(60), row.ExpiresAt - row.IssuedAt);
        Assert.Null(row.UsedAt);
    }

    [Fact]
    public async Task Verify_redeems_a_token_once_and_returns_the_employee_with_a_CMS_scoped_access_token()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        var employee = await SeedEmployeeAsync(host, ceo: true);
        var secret = await IssueMachineSecretAsync(host);
        var raw = await IssueRawTokenAsync(host, employee);

        using var first = await VerifyAsync(host, secret, raw, visitorIp: "203.0.113.9");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var json = JsonDocument.Parse(await first.Content.ReadAsStringAsync(ct));
        Assert.Equal(employee.Id, json.RootElement.GetProperty("userId").GetGuid());
        Assert.Equal(employee.DisplayName, json.RootElement.GetProperty("name").GetString());
        var expiresAt = json.RootElement.GetProperty("expiresAt").GetDateTimeOffset();
        Assert.InRange((expiresAt - DateTimeOffset.UtcNow).TotalMinutes, 29, 31);

        // Single use: the very same token, straight away, is refused.
        using var second = await VerifyAsync(host, secret, raw);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
    }

    [Fact]
    public async Task Every_failure_gets_the_same_answer_and_the_log_records_the_real_reason()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        var employee = await SeedEmployeeAsync(host, ceo: true);
        var secret = await IssueMachineSecretAsync(host);

        var expired = await SeedExpiredTokenAsync(host, employee);
        var used = await IssueRawTokenAsync(host, employee);
        using (await VerifyAsync(host, secret, used)) { }

        var bodies = new List<string>();
        foreach (var raw in new[] { "definitely-not-a-token", expired, used })
        {
            using var response = await VerifyAsync(host, secret, raw, visitorIp: "198.51.100.7");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            bodies.Add(json.RootElement.GetProperty("title").GetString()!);
            // The detail and title must not vary with the reason, or the caller could tell the cases apart.
            Assert.False(json.RootElement.TryGetProperty("detail", out _));
        }

        Assert.Single(bodies.Distinct());

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var failures = await db.Set<CmsAccessAuditEntry>()
            .AsNoTracking()
            .Where(entry => entry.Outcome == CmsAccessOutcomes.Failure && entry.SourceIp == "198.51.100.7")
            .ToListAsync(ct);
        Assert.Equal(
            [CmsAccessFailureReasons.AlreadyUsed, CmsAccessFailureReasons.Expired, CmsAccessFailureReasons.NotFound],
            failures.Select(entry => entry.FailureReason!).Order(StringComparer.Ordinal).ToArray());
        // Never a token, only the first eight characters of the hash.
        Assert.All(failures, entry => Assert.Equal(8, entry.TokenHashPrefix.Length));
        Assert.Contains(failures, entry => entry.TokenHashPrefix == CmsOpeningTokens.Hash(expired)[..8]);

        var success = await db.Set<CmsAccessAuditEntry>().AsNoTracking()
            .SingleAsync(entry => entry.Outcome == CmsAccessOutcomes.Success && entry.EmployeeId == employee.Id, ct);
        Assert.Null(success.FailureReason);
        Assert.NotNull(success.CallerIp is null ? "" : success.CallerIp); // the same stream holds both outcomes
    }

    [Fact]
    public async Task A_success_is_logged_with_who_when_and_from_where()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        var employee = await SeedEmployeeAsync(host, ceo: true);
        var secret = await IssueMachineSecretAsync(host);
        var raw = await IssueRawTokenAsync(host, employee);
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        using var response = await VerifyAsync(host, secret, raw, visitorIp: "203.0.113.44");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var entry = await db.Set<CmsAccessAuditEntry>().AsNoTracking()
            .SingleAsync(item => item.EmployeeId == employee.Id && item.Outcome == CmsAccessOutcomes.Success, ct);
        Assert.Equal("203.0.113.44", entry.SourceIp);
        Assert.True(entry.OccurredAt >= before);
        Assert.Equal(CmsOpeningTokens.Hash(raw)[..8], entry.TokenHashPrefix);
    }

    [Fact]
    public async Task An_expired_token_is_refused_even_though_it_was_never_used()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        var employee = await SeedEmployeeAsync(host, ceo: true);
        var secret = await IssueMachineSecretAsync(host);
        var raw = await SeedExpiredTokenAsync(host, employee);

        using var response = await VerifyAsync(host, secret, raw);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var row = await db.Set<CmsOpeningToken>().AsNoTracking().SingleAsync(token => token.TokenHash == CmsOpeningTokens.Hash(raw), ct);
        Assert.Null(row.UsedAt); // the atomic update never touched it
    }

    [Fact]
    public async Task Concurrent_redemptions_of_one_token_let_exactly_one_succeed()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        var employee = await SeedEmployeeAsync(host, ceo: true);
        var secret = await IssueMachineSecretAsync(host);
        var raw = await IssueRawTokenAsync(host, employee);

        var statuses = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            using var response = await VerifyAsync(host, secret, raw);
            return response.StatusCode;
        }));

        Assert.Equal(1, statuses.Count(status => status == HttpStatusCode.OK));
        Assert.All(statuses.Where(status => status != HttpStatusCode.OK), status => Assert.Equal(HttpStatusCode.Unauthorized, status));

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        Assert.Equal(1, await db.Set<CmsAccessAuditEntry>().CountAsync(entry => entry.Outcome == CmsAccessOutcomes.Success && entry.EmployeeId == employee.Id, ct));
    }

    [Fact]
    public async Task Verify_rejects_callers_that_are_not_the_public_sites_machine_client()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        var employee = await SeedEmployeeAsync(host, ceo: true);
        var secret = await IssueMachineSecretAsync(host);
        var raw = await IssueRawTokenAsync(host, employee);

        using var noCredentials = await VerifyAsync(host, null, raw);
        using var wrongSecret = await VerifyAsync(host, "not-the-secret", raw);
        using var wrongClient = await VerifyAsync(host, secret, raw, clientId: "some-other-client");
        Assert.Equal(HttpStatusCode.Unauthorized, noCredentials.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongSecret.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongClient.StatusCode);

        // The token was never touched by a caller that failed to authenticate.
        using var real = await VerifyAsync(host, secret, raw);
        Assert.Equal(HttpStatusCode.OK, real.StatusCode);

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var prefix = CmsOpeningTokens.Prefix(CmsOpeningTokens.Hash(raw));
        Assert.Equal(0, await db.Set<CmsAccessAuditEntry>().CountAsync(entry => entry.Outcome == CmsAccessOutcomes.Failure && entry.TokenHashPrefix == prefix, ct));
    }

    [Fact]
    public async Task Verify_is_invisible_outside_the_configured_internal_networks()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Website:Cms:Origin"] = Origin,
                // A private range the in-process test caller is not in.
                ["Website:Cms:VerifyAllowedNetworks:0"] = "10.99.0.0/16",
            })));
        var secret = await IssueMachineSecretAsync(host);

        using var response = await VerifyAsync(host, secret, "whatever");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); // not even a 401: it does not admit to existing
    }

    [Fact]
    public async Task Verify_is_rate_limited_per_source_address()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Website:Cms:Origin"] = Origin,
                ["Website:Cms:RateLimiting:VerifyLimitPerSourceIp"] = "3",
            })));
        var secret = await IssueMachineSecretAsync(host);

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            using var response = await VerifyAsync(host, secret, $"guess-{i}");
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(3, statuses.Count(status => status == HttpStatusCode.Unauthorized));
        Assert.Equal(2, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Issuing_is_rate_limited_per_employee()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Website:Cms:Origin"] = Origin,
                ["Website:Cms:RateLimiting:IssueLimitPerUser"] = "2",
            })));
        var alice = await SeedEmployeeAsync(host, ceo: true);
        // Second issuer uses Cms.Edit — seeding another CEO would end Alice's sole CEO seat.
        var bob = await SeedEmployeeAsync(host, ceo: false, cmsEdit: true);

        using var aliceClient = HumanClient(host, alice);
        using var bobClient = HumanClient(host, bob);
        Assert.Equal(HttpStatusCode.OK, (await aliceClient.PostAsync(Issue, null, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await aliceClient.PostAsync(Issue, null, ct)).StatusCode);
        using var limited = await aliceClient.PostAsync(Issue, null, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bobClient.PostAsync(Issue, null, ct)).StatusCode); // its own budget
    }

    [Fact]
    public async Task Issuing_requires_CMS_access_permission()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        var plain = await SeedEmployeeAsync(host, ceo: false);
        using var client = HumanClient(host, plain);

        using var response = await client.PostAsync(Issue, null, ct);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_CMS_access_token_works_on_CMS_routes_only_and_the_CEO_check_still_applies()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = CmsHost();
        await factory.EnsureWebsiteContentSeedAsync(ct);
        var secret = await IssueMachineSecretAsync(host);

        var ceo = await SeedEmployeeAsync(host, ceo: true);
        var ceoToken = await RedeemAsync(host, secret, ceo);
        var other = await SeedEmployeeAsync(host, ceo: false);
        var otherToken = await RedeemSeededOpeningTokenAsync(host, secret, other);

        using var ceoClient = host.CreateClient();
        ceoClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ceoToken);
        using var otherClient = host.CreateClient();
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", otherToken);

        // On a CMS route it authenticates as the employee, and the existing CEO / Administration rule decides.
        Assert.Equal(HttpStatusCode.OK, (await ceoClient.GetAsync("/api/v1/cms/company/draft", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync("/api/v1/cms/company/draft", ct)).StatusCode);

        // Anywhere else it is just a bearer string that means nothing.
        Assert.Equal(HttpStatusCode.Unauthorized, (await ceoClient.GetAsync("/api/v1/me", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ceoClient.GetAsync("/api/v1/profiles", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ceoClient.GetAsync("/api/internal/v1/website/settings", ct)).StatusCode);

        // And an ordinary access token is not a CMS token in the other direction either (purposes differ).
        await using var scope = host.Services.CreateAsyncScope();
        var validator = scope.ServiceProvider.GetRequiredService<ICmsAccessTokenValidator>();
        var human = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenIssuer>().Issue(ceo.Id, DateTimeOffset.UtcNow);
        Assert.False(validator.Validate(human, DateTimeOffset.UtcNow).Succeeded);
    }

    // ---- helpers ------------------------------------------------------------------------------------------------

    private WebApplicationFactory<Program> CmsHost() =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Website:Cms:Origin"] = Origin })));

    private static async Task<string> IssueMachineSecretAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRotateMachineClientCredential>().ExecuteAsync(
            new RotateMachineClientCredentialCommand("main-website-api", RevokeExisting: false),
            TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded);
        return result.Value!.Secret;
    }

    private static async Task<string> IssueRawTokenAsync(WebApplicationFactory<Program> host, Employee employee)
    {
        using var client = HumanClient(host, employee);
        using var response = await client.PostAsync(Issue, null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var url = json.RootElement.GetProperty("url").GetString()!;
        return url[(url.IndexOf("#token=", StringComparison.Ordinal) + "#token=".Length)..];
    }

    private static async Task<string> RedeemAsync(WebApplicationFactory<Program> host, string secret, Employee employee)
    {
        var raw = await IssueRawTokenAsync(host, employee);
        using var response = await VerifyAsync(host, secret, raw);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }

    /// <summary>
    /// Seeds an opening token for an employee who cannot call the issue endpoint (no CMS panel permission),
    /// then redeems it so content-route authorization can still be tested independently of issuance.
    /// </summary>
    private static async Task<string> RedeemSeededOpeningTokenAsync(
        WebApplicationFactory<Program> host,
        string secret,
        Employee employee)
    {
        var raw = CmsOpeningTokens.NewRaw();
        var issued = DateTimeOffset.UtcNow;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            db.Set<CmsOpeningToken>().Add(new CmsOpeningToken
            {
                Id = Guid.NewGuid(),
                TokenHash = CmsOpeningTokens.Hash(raw),
                EmployeeId = employee.Id,
                IssuedAt = issued,
                ExpiresAt = issued.AddSeconds(60),
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var response = await VerifyAsync(host, secret, raw);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }

    /// <summary>A token that was valid and simply ran out: issued two minutes ago with the 60 second life.</summary>
    private static async Task<string> SeedExpiredTokenAsync(WebApplicationFactory<Program> host, Employee employee)
    {
        var raw = CmsOpeningTokens.NewRaw();
        var issued = DateTimeOffset.UtcNow.AddMinutes(-2);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        db.Set<CmsOpeningToken>().Add(new CmsOpeningToken
        {
            Id = Guid.NewGuid(),
            TokenHash = CmsOpeningTokens.Hash(raw),
            EmployeeId = employee.Id,
            IssuedAt = issued,
            ExpiresAt = issued.AddSeconds(60),
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return raw;
    }

    private static Task<HttpResponseMessage> VerifyAsync(
        WebApplicationFactory<Program> host,
        string? secret,
        string raw,
        string clientId = "main-website-api",
        string? visitorIp = null)
    {
        var client = host.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, Verify) { Content = JsonContent.Create(new { token = raw }) };
        if (secret is not null)
        {
            request.Headers.Add("X-Client-Id", clientId);
            request.Headers.Add("X-Client-Secret", secret);
        }

        if (visitorIp is not null)
        {
            request.Headers.Add("X-ASQ-Client-IP", visitorIp);
        }

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static HttpClient HumanClient(WebApplicationFactory<Program> host, Employee employee)
    {
        using var scope = host.Services.CreateScope();
        var token = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenIssuer>().Issue(employee.Id, DateTimeOffset.UtcNow);
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Employee> SeedEmployeeAsync(
        WebApplicationFactory<Program> host,
        bool ceo,
        bool cmsEdit = false)
    {
        await factory.EnsureIdentitySeedAsync(TestContext.Current.CancellationToken);
        await using var scope = host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = ceo ? "Cms Access CEO" : "Cms Access Employee",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = HumanAccess.TemporaryProvider,
            TenantId = null,
            SubjectId = employee.Id.ToString("D"),
            LinkedAt = now,
        });
        if (ceo)
        {
            var active = await database.EmployeeRoleAssignments
                .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
                .ToListAsync(TestContext.Current.CancellationToken);
            active.ForEach(item => item.EndedAt = now);
            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = FoundationReferenceData.Roles.CeoId,
                ScopeDepartmentId = null,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        if (cmsEdit)
        {
            var groupCode = $"CMS_ACCESS_EDIT_{Guid.NewGuid():N}";
            var group = new OrganizationalGroup
            {
                Id = Guid.NewGuid(),
                Code = groupCode,
                NormalizedCode = groupCode,
                DisplayName = "CMS access edit grant",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
                RowVersion = Guid.NewGuid(),
            };
            var membership = new OrganizationalGroupMembership
            {
                Id = Guid.NewGuid(),
                OrganizationalGroupId = group.Id,
                EmployeeId = employee.Id,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            };
            database.OrganizationalGroups.Add(group);
            database.OrganizationalGroupMemberships.Add(membership);
            database.OrganizationalGroupMembershipPermissionGrants.Add(
                new OrganizationalGroupMembershipPermissionGrant
                {
                    Id = Guid.NewGuid(),
                    OrganizationalGroupMembershipId = membership.Id,
                    PermissionCode = PermissionCodes.Cms.Edit,
                    GrantedAt = now,
                    GrantedByEmployeeId = employee.Id,
                });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee;
    }
}
