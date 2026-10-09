using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// D-035, the permanent request-identity adapter: the <c>identity_access</c> token names the employee (<c>sub</c> is
/// <c>employees.id</c>) and the request resolves to that employee with no <c>employee_identity_links</c> row involved.
/// Every request here carries a real token; none uses the factory's identity override.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class RequestIdentityApiTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task The_accessor_reports_the_employee_named_by_a_valid_token_as_the_subject_from_a_bearer_header_or_the_cookie()
    {
        var employeeId = Guid.NewGuid();
        var token = IssueToken(employeeId, DateTimeOffset.UtcNow);

        foreach (var context in new[] { WithBearer(token), WithCookie(token) })
        {
            var identity = await Accessor(context).ReadAsync(TestContext.Current.CancellationToken);

            Assert.True(identity.IsAuthenticated);
            Assert.Equal(employeeId.ToString("D"), identity.SubjectId);
        }
    }

    [Fact]
    public async Task The_accessor_reports_nobody_without_a_token_or_with_a_malformed_or_expired_one()
    {
        var expired = IssueToken(Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(-1));

        foreach (var context in new[] { new DefaultHttpContext(), WithBearer("not-a-token"), WithBearer(expired) })
        {
            var identity = await Accessor(context).ReadAsync(TestContext.Current.CancellationToken);

            Assert.False(identity.IsAuthenticated);
            Assert.Null(identity.SubjectId);
        }
    }

    [Fact]
    public async Task An_authenticated_request_resolves_the_employee_from_sub_alone_and_never_queries_the_identity_links_table()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync(EmploymentStatus.Active);
        var capture = new SqlCapture();
        using var host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.ConfigureDbContext<InternalSystemDbContext>(options => options.AddInterceptors(capture))));
        using var client = host.CreateClient();
        // A derived host generates its own token-signing key, so its tokens are issued from its own services.
        var token = host.Services.GetRequiredService<IHumanAccessTokenIssuer>().Issue(employeeId, DateTimeOffset.UtcNow);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.GetAsync("/api/v1/calendar", cancellationToken);

        // No link row was ever created for this employee, yet the module resolved them and served the request.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(capture.Commands, sql => sql.Contains("internal.employees", StringComparison.Ordinal));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("employee_identity_links", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_token_for_an_inactive_or_unknown_employee_is_refused_and_an_anonymous_request_is_401()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var deactivatedToken = IssueToken(await SeedEmployeeAsync(EmploymentStatus.Deactivated), DateTimeOffset.UtcNow);
        var unknownToken = IssueToken(Guid.NewGuid(), DateTimeOffset.UtcNow);

        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);

        foreach (var token in new[] { deactivatedToken, unknownToken })
        {
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);
        }
    }

    private HumanAccessExternalRequestIdentityAccessor Accessor(HttpContext context) =>
        new(
            new HttpContextAccessor { HttpContext = context },
            factory.Services.GetRequiredService<IHumanAccessTokenValidator>(),
            factory.Services.GetRequiredService<ICmsAccessTokenValidator>(),
            TimeProvider.System);

    private string IssueToken(Guid employeeId, DateTimeOffset now) =>
        factory.Services.GetRequiredService<IHumanAccessTokenIssuer>().Issue(employeeId, now);

    private static DefaultHttpContext WithBearer(string token)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Authorization = "Bearer " + token;
        return context;
    }

    private static DefaultHttpContext WithCookie(string token)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{HumanAccess.AccessCookieName}={token}";
        return context;
    }

    private async Task<Guid> SeedEmployeeAsync(EmploymentStatus status)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = "Request identity employee",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            RoleId = FoundationReferenceData.Roles.EmployeeId,
            StartedAt = now,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
        return employee.Id;
    }

    private sealed class SqlCapture : DbCommandInterceptor
    {
        private readonly ConcurrentQueue<string> _commands = new();

        public IReadOnlyCollection<string> Commands => _commands.ToArray();

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            _commands.Enqueue(command.CommandText);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            _commands.Enqueue(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
