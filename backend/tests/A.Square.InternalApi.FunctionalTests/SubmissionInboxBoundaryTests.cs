using System.Net;
using System.Net.Http.Json;
using A.Square.InternalApi.Authorization;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class SubmissionInboxBoundaryTests(InternalApiWebApplicationFactory factory) :
    IClassFixture<InternalApiWebApplicationFactory>
{
    private static readonly Guid TenantId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid ObjectId = Guid.Parse("40000000-0000-0000-0000-000000000001");

    [Theory]
    [InlineData("career-applications")]
    [InlineData("service-requests")]
    public async Task Submission_inbox_is_challenged_without_authentication(string resource)
    {
        using var response = await factory.CreateClient().GetAsync($"/api/internal/v1/{resource}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(BusinessRole.Employee, "career-applications")]
    [InlineData(BusinessRole.Head, "service-requests")]
    [InlineData(BusinessRole.GlobalAdministrator, "career-applications")]
    public async Task Submission_inbox_denies_roles_outside_CEO_or_committee(
        BusinessRole role,
        string resource)
    {
        using var client = CreateActorClient(role);
        using var response = await client.GetAsync($"/api/internal/v1/{resource}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CEO_submission_read_fails_closed_when_website_boundary_is_unavailable()
    {
        using var client = CreateActorClient(BusinessRole.ChiefExecutiveOfficer);
        using var response = await client.GetAsync("/api/internal/v1/career-applications");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Committee_submission_read_is_allowed_but_still_fails_closed_without_website_boundary()
    {
        using var client = CreateActorClient(BusinessRole.Employee, committee: true);
        using var response = await client.GetAsync("/api/internal/v1/service-requests");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Only_CEO_can_attempt_submission_transitions()
    {
        var id = Guid.Parse("70000000-0000-0000-0000-000000000001");
        using var employee = CreateActorClient(BusinessRole.Employee);
        using var denied = await employee.PostAsJsonAsync(
            $"/api/internal/v1/career-applications/{id:D}/transitions",
            new { toStatus = "UnderReview", expectedVersion = 0, operationId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var ceo = CreateActorClient(BusinessRole.ChiefExecutiveOfficer);
        using var unavailable = await ceo.PostAsJsonAsync(
            $"/api/internal/v1/career-applications/{id:D}/transitions",
            new { toStatus = "UnderReview", expectedVersion = 0, operationId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
    }

    [Theory]
    [InlineData("career-applications/70000000-0000-0000-0000-000000000001/cv")]
    [InlineData("service-requests/70000000-0000-0000-0000-000000000001/attachments/71000000-0000-0000-0000-000000000001")]
    public async Task Submission_file_downloads_fail_closed_until_the_mediated_file_gateway_exists(string path)
    {
        using var anonymous = await factory.CreateClient().GetAsync($"/api/internal/v1/{path}");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var client = CreateActorClient(BusinessRole.ChiefExecutiveOfficer);
        using var response = await client.GetAsync($"/api/internal/v1/{path}");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private HttpClient CreateActorClient(BusinessRole role, bool committee = false)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, "submission-test-actor");
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.TenantHeader, TenantId.ToString("D"));
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.ObjectHeader, ObjectId.ToString("D"));
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.BusinessRoleHeader, role.ToString());
        if (committee)
        {
            client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.CommitteeHeader, "true");
        }

        return client;
    }
}
