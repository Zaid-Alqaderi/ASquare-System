using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Sessions.CreateSession;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Sessions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>D-037: browser-callable refresh with a route-scoped cookie, rotation and reuse detection.</summary>
[Collection(HostCollection.Name)]
public sealed class BrowserSessionRefreshTests(InternalSystemWebApplicationFactory factory)
{
    private const string RefreshPath = "/api/v1/session/refresh";

    [Fact]
    public async Task Refresh_returns_a_new_access_token_and_rotates_the_route_scoped_cookie()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync("refresh-rotate@a-square.org", cancellationToken);
        var first = await StartSessionAsync(employeeId, cancellationToken);

        using var client = CreateCookielessClient();
        var establish = await PostWithCookiesAsync(client, "/api/v1/session/establish", first, cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, establish.StatusCode);
        var establishedRefresh = SetCookie(establish, HumanAccess.RefreshCookieName);
        Assert.Equal(RefreshPath, CookiePath(establishedRefresh));
        Assert.Equal("/", CookiePath(SetCookie(establish, HumanAccess.AccessCookieName)));

        var refresh = await PostRefreshAsync(client, first.RefreshToken, cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, refresh.StatusCode);

        var newRefreshCookie = SetCookie(refresh, HumanAccess.RefreshCookieName);
        var newRefreshToken = CookieValue(newRefreshCookie);
        Assert.NotEqual(first.RefreshToken, newRefreshToken);
        Assert.Equal(RefreshPath, CookiePath(newRefreshCookie));
        Assert.Contains("httponly", newRefreshCookie, StringComparison.OrdinalIgnoreCase);
        // Outside Development the Host is behind a TLS-terminating proxy, so it must not depend on Request.IsHttps.
        Assert.Contains("secure", newRefreshCookie.Split(';').Select(part => part.Trim()), StringComparer.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", newRefreshCookie, StringComparison.OrdinalIgnoreCase);

        var newAccessCookie = SetCookie(refresh, HumanAccess.AccessCookieName);
        var newAccessToken = CookieValue(newAccessCookie);
        Assert.NotEqual(first.AccessToken, newAccessToken);
        Assert.Equal("/", CookiePath(newAccessCookie));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var access = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenValidator>()
                .Validate(newAccessToken, DateTimeOffset.UtcNow);
            Assert.True(access.Succeeded);
            Assert.Equal(employeeId, access.Value!.EmployeeId);
        }

        using var me = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me");
        me.Headers.Add("Cookie", $"{HumanAccess.AccessCookieName}={newAccessToken}");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(me, cancellationToken)).StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<ISessionTokenProvider>();
            var old = await database.Set<EmployeeSession>().SingleAsync(
                session => session.Id == first.SessionId,
                cancellationToken);
            var replacement = await database.Set<EmployeeSession>().SingleAsync(
                session => session.RefreshHash == hasher.Hash(newRefreshToken),
                cancellationToken);
            Assert.NotNull(old.RevokedAt);
            Assert.Equal(replacement.Id, old.ReplacedBySessionId);
            Assert.Null(replacement.RevokedAt);
        }
    }

    [Fact]
    public async Task Refresh_without_the_cookie_is_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = CreateCookielessClient();
        var response = await client.PostAsync(RefreshPath, content: null, cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Reusing_a_rotated_refresh_token_revokes_the_whole_session_family_and_is_audited()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync("refresh-reuse@a-square.org", cancellationToken);
        var original = await StartSessionAsync(employeeId, cancellationToken);
        var otherDevice = await StartSessionAsync(employeeId, cancellationToken);

        using var client = CreateCookielessClient();
        var firstRefresh = await PostRefreshAsync(client, original.RefreshToken, cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, firstRefresh.StatusCode);
        var second = CookieValue(SetCookie(firstRefresh, HumanAccess.RefreshCookieName));
        var secondRefresh = await PostRefreshAsync(client, second, cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, secondRefresh.StatusCode);
        var third = CookieValue(SetCookie(secondRefresh, HumanAccess.RefreshCookieName));

        // An attacker (or a stale tab) replays the very first token, long since rotated.
        var replay = await PostRefreshAsync(client, original.RefreshToken, cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, replay.StatusCode);
        // The browser must drop the route-scoped refresh cookie (a delete at Path=/ would not match it), the access
        // cookie, and any legacy Path=/ refresh cookie.
        var deletions = replay.Headers.GetValues("Set-Cookie")
            .Where(header => header.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase))
            .Select(header => (Name: header.Split('=')[0], Path: CookiePath(header)))
            .ToArray();
        Assert.Contains((HumanAccess.AccessCookieName, "/"), deletions);
        Assert.Contains((HumanAccess.RefreshCookieName, RefreshPath), deletions);
        Assert.Contains((HumanAccess.RefreshCookieName, "/"), deletions);

        // The newest token in the family is dead too, even though it was never presented twice.
        var latest = await PostRefreshAsync(client, third, cancellationToken);
        Assert.NotEqual(HttpStatusCode.NoContent, latest.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<ISessionTokenProvider>();
        var family = await database.Set<EmployeeSession>()
            .Where(session => session.RefreshHash == hasher.Hash(original.RefreshToken)
                || session.RefreshHash == hasher.Hash(second)
                || session.RefreshHash == hasher.Hash(third))
            .ToListAsync(cancellationToken);
        Assert.Equal(3, family.Count);
        Assert.All(family, session => Assert.NotNull(session.RevokedAt));

        // A different sign-in of the same employee is a different family and is left alone.
        var unrelated = await database.Set<EmployeeSession>().SingleAsync(
            session => session.Id == otherDevice.SessionId,
            cancellationToken);
        Assert.Null(unrelated.RevokedAt);

        Assert.Equal(
            1,
            await database.SharedAuditEvents.CountAsync(
                audit => audit.ActorEmployeeId == employeeId
                    && audit.ModuleCode == IdentityAuditCodes.ModuleCode
                    && audit.ActionCode == IdentityAuditCodes.SessionFamilyRevoked,
                cancellationToken));
    }

    [Fact]
    public async Task Refresh_past_the_absolute_session_lifetime_is_rejected_exactly_like_an_expired_session()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync("refresh-cap@a-square.org", cancellationToken);
        var expired = await StartSessionAsync(employeeId, cancellationToken);
        var capped = await StartSessionAsync(employeeId, cancellationToken);
        var young = await StartSessionAsync(employeeId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        // "expired" ran out of its own 14-day window; "capped" is well inside its window (a refresh just happened) but
        // its family began before the absolute lifetime; "young" is a family a day short of the cap.
        await RedateSessionAsync(expired.SessionId, now.AddDays(-15), now.AddMinutes(-1), cancellationToken);
        await RedateSessionAsync(capped.SessionId, now.AddDays(-31), now.AddDays(13), cancellationToken);
        await RedateSessionAsync(young.SessionId, now.AddDays(-29), now.AddDays(13), cancellationToken);

        using var client = CreateCookielessClient();
        var expiredResponse = await PostRefreshAsync(client, expired.RefreshToken, cancellationToken);
        var cappedResponse = await PostRefreshAsync(client, capped.RefreshToken, cancellationToken);
        var youngResponse = await PostRefreshAsync(client, young.RefreshToken, cancellationToken);

        Assert.NotEqual(HttpStatusCode.NoContent, expiredResponse.StatusCode);
        Assert.Equal(expiredResponse.StatusCode, cappedResponse.StatusCode);
        Assert.Equal(
            await BodyWithoutTraceIdAsync(expiredResponse, cancellationToken),
            await BodyWithoutTraceIdAsync(cappedResponse, cancellationToken));
        Assert.Equal(DeletedCookies(expiredResponse), DeletedCookies(cappedResponse));
        Assert.Contains((HumanAccess.RefreshCookieName, RefreshPath), DeletedCookies(cappedResponse));

        // The same family, still under the cap, keeps refreshing normally.
        Assert.Equal(HttpStatusCode.NoContent, youngResponse.StatusCode);
    }

    [Fact]
    public async Task Logout_still_ends_the_session_although_the_refresh_cookie_is_route_scoped()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync("refresh-logout@a-square.org", cancellationToken);
        var session = await StartSessionAsync(employeeId, cancellationToken);

        using var client = CreateCookielessClient();
        // A browser sends the access cookie (Path=/) to logout but not the refresh cookie (Path=refresh route).
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/v1/session/logout");
        logout.Headers.Add("Cookie", $"{HumanAccess.AccessCookieName}={session.AccessToken}");
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(logout, cancellationToken)).StatusCode);

        var refresh = await PostRefreshAsync(client, session.RefreshToken, cancellationToken);
        Assert.NotEqual(HttpStatusCode.NoContent, refresh.StatusCode);
    }

    // Problem details carry a per-request trace id; everything else in the body has to match.
    private static async Task<string> BodyWithoutTraceIdAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken))!.AsObject();
        body.Remove("traceId");
        return body.ToJsonString();
    }

    private static (string Name, string? Path)[] DeletedCookies(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie")
            .Where(header => header.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase))
            .Select(header => (Name: header.Split('=')[0], Path: CookiePath(header)))
            .Order()
            .ToArray();

    private async Task RedateSessionAsync(
        Guid sessionId,
        DateTimeOffset familyStartedAt,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var session = await database.Set<EmployeeSession>().SingleAsync(candidate => candidate.Id == sessionId, cancellationToken);
        session.FamilyStartedAt = familyStartedAt;
        session.CreatedAt = familyStartedAt;
        session.ExpiresAt = expiresAt;
        await database.SaveChangesAsync(cancellationToken);
    }

    private HttpClient CreateCookielessClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static async Task<HttpResponseMessage> PostRefreshAsync(
        HttpClient client,
        string refreshToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, RefreshPath);
        request.Headers.Add("Cookie", $"{HumanAccess.RefreshCookieName}={refreshToken}");
        return await client.SendAsync(request, cancellationToken);
    }

    private static async Task<HttpResponseMessage> PostWithCookiesAsync(
        HttpClient client,
        string url,
        StartedSession session,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new { accessToken = session.AccessToken, refreshToken = session.RefreshToken }),
        };
        return await client.SendAsync(request, cancellationToken);
    }

    private static string SetCookie(HttpResponseMessage response, string name) =>
        response.Headers.GetValues("Set-Cookie").Single(header => header.StartsWith($"{name}=", StringComparison.Ordinal));

    private static string CookieValue(string setCookie) => setCookie.Split(';')[0][(setCookie.IndexOf('=') + 1)..];

    private static string? CookiePath(string setCookie) =>
        setCookie.Split(';')
            .Select(part => part.Trim())
            .FirstOrDefault(part => part.StartsWith("path=", StringComparison.OrdinalIgnoreCase))?[5..];

    private async Task<Guid> SeedEmployeeAsync(string email, CancellationToken cancellationToken)
    {
        await factory.EnsureIdentitySeedAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var employeeId = Guid.NewGuid();
        database.Set<Employee>().Add(new Employee
        {
            Id = employeeId,
            EmployeeNumber = employeeId.ToString("N")[..16],
            Username = $"test-{employeeId:N}",
            DisplayName = "Refresh User",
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
            CreatedAt = now,
            UpdatedAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
        return employeeId;
    }

    private async Task<StartedSession> StartSessionAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var created = await scope.ServiceProvider.GetRequiredService<ICreateSession>()
            .ExecuteAsync(new CreateSessionCommand(employeeId), cancellationToken);
        Assert.True(created.Succeeded);
        var accessToken = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenIssuer>()
            .Issue(employeeId, DateTimeOffset.UtcNow);
        return new StartedSession(created.Value!.SessionId, created.Value.RefreshToken, accessToken);
    }

    private sealed record StartedSession(Guid SessionId, string RefreshToken, string AccessToken);
}
