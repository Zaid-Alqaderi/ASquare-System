using System.Net;
using A.Square.InternalApi.Authorization;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class Wp2AuthorizationTests(InternalApiWebApplicationFactory factory) :
    IClassFixture<InternalApiWebApplicationFactory>
{
    private static readonly Guid AllowedDepartmentId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid OtherDepartmentId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid ResourceId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid TenantId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid ObjectId = Guid.Parse("40000000-0000-0000-0000-000000000001");
    private static readonly Guid ScopeGroupId = Guid.Parse("50000000-0000-0000-0000-000000000001");

    public static TheoryData<BusinessRole, string, HttpStatusCode> BusinessMatrix()
    {
        var data = new TheoryData<BusinessRole, string, HttpStatusCode>();
        foreach (var role in Enum.GetValues<BusinessRole>())
        {
            foreach (var capability in InternalCapabilities.All)
            {
                var expected = BusinessCapabilityMatrix.Allows(role, capability)
                    && (!IsDepartmentScoped(capability)
                        || role == BusinessRole.ChiefExecutiveOfficer)
                    ? HttpStatusCode.OK
                    : HttpStatusCode.Forbidden;
                data.Add(role, capability, expected);
            }
        }

        return data;
    }

    public static TheoryData<BusinessRole, string> ScopedCapabilities()
    {
        var data = new TheoryData<BusinessRole, string>();
        foreach (var role in Enum.GetValues<BusinessRole>())
        {
            data.Add(role, InternalCapabilities.CareerApplicationRead);
            data.Add(role, InternalCapabilities.ServiceRequestRead);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(BusinessMatrix))]
    public async Task Named_capabilities_enforce_the_complete_business_role_matrix(
        BusinessRole role,
        string capability,
        HttpStatusCode expected)
    {
        using var client = CreateActorClient(role, AllowedDepartmentId);

        using var response = await client.GetAsync($"/api/v1/wp2-authorization-probe/capabilities/{capability}");

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ScopedCapabilities))]
    public async Task Department_resources_allow_only_eligible_roles_with_the_exact_scope(
        BusinessRole role,
        string capability)
    {
        using var client = CreateActorClient(role, AllowedDepartmentId);

        using var allowed = await client.GetAsync(ResourcePath(AllowedDepartmentId, capability));
        using var crossDepartment = await client.GetAsync(ResourcePath(OtherDepartmentId, capability));

        var expectedAllowed = BusinessCapabilityMatrix.Allows(role, capability)
            ? HttpStatusCode.OK
            : HttpStatusCode.NotFound;
        Assert.Equal(expectedAllowed, allowed.StatusCode);
        var expectedCrossDepartment = role == BusinessRole.ChiefExecutiveOfficer
            ? HttpStatusCode.OK
            : HttpStatusCode.NotFound;
        Assert.Equal(expectedCrossDepartment, crossDepartment.StatusCode);
    }

    [Theory]
    [InlineData(null, null, null, null)]
    [InlineData("not-a-guid", "40000000-0000-0000-0000-000000000001", "Head", "10000000-0000-0000-0000-000000000001")]
    [InlineData("30000000-0000-0000-0000-000000000001", "not-a-guid", "Head", "10000000-0000-0000-0000-000000000001")]
    [InlineData("30000000-0000-0000-0000-000000000001", "40000000-0000-0000-0000-000000000001", "Unknown", "10000000-0000-0000-0000-000000000001")]
    [InlineData("30000000-0000-0000-0000-000000000001", "40000000-0000-0000-0000-000000000001", "Head", "not-a-guid")]
    public async Task Authenticated_but_missing_or_malformed_actor_data_fails_closed(
        string? tenant,
        string? objectId,
        string? role,
        string? department)
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, "malformed-actor");
        AddIfPresent(client, TestInternalAuthenticationHandler.TenantHeader, tenant);
        AddIfPresent(client, TestInternalAuthenticationHandler.ObjectHeader, objectId);
        AddIfPresent(client, TestInternalAuthenticationHandler.BusinessRoleHeader, role);
        AddIfPresent(client, TestInternalAuthenticationHandler.DepartmentsHeader, department);

        using var response = await client.GetAsync(
            $"/api/v1/wp2-authorization-probe/capabilities/{InternalCapabilities.ChatUse}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Group_claim_overage_fails_closed()
    {
        using var client = CreateActorClient(BusinessRole.ChiefExecutiveOfficer, AllowedDepartmentId);
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.GroupOverageHeader, "true");

        using var response = await client.GetAsync(
            $"/api/v1/wp2-authorization-probe/capabilities/{InternalCapabilities.ContentManage}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Committee_members_can_read_submissions_without_global_business_role()
    {
        using var client = CreateActorClient(BusinessRole.GlobalAdministrator, AllowedDepartmentId);
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.CommitteeHeader, "true");

        using var response = await client.GetAsync(
            $"/api/v1/wp2-authorization-probe/capabilities/{InternalCapabilities.CareerApplicationRead}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_resource_enumeration_is_challenged_without_existence_leak()
    {
        using var client = factory.CreateClient();

        using var first = await client.GetAsync(ResourcePath(AllowedDepartmentId, InternalCapabilities.CareerApplicationRead));
        using var second = await client.GetAsync(ResourcePath(OtherDepartmentId, InternalCapabilities.CareerApplicationRead));

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(first.StatusCode, second.StatusCode);
    }

    [Theory]
    [InlineData(WorkflowApplicationRole.CareerReviewer, WorkflowApplicationRole.CareerReviewer, true)]
    [InlineData(WorkflowApplicationRole.CareerDecisionManager, WorkflowApplicationRole.CareerReviewer, true)]
    [InlineData(WorkflowApplicationRole.CareerReviewer, WorkflowApplicationRole.CareerDecisionManager, false)]
    [InlineData(WorkflowApplicationRole.ServiceRequestDecisionManager, WorkflowApplicationRole.ServiceRequestReviewer, true)]
    [InlineData(WorkflowApplicationRole.SubmissionAuditor, WorkflowApplicationRole.CareerReviewer, false)]
    [InlineData(WorkflowApplicationRole.PrivacyOperator, WorkflowApplicationRole.ServiceRequestReviewer, false)]
    public async Task Workflow_policies_require_an_exact_mapped_tuple_and_only_documented_inheritance(
        WorkflowApplicationRole assignedRole,
        WorkflowApplicationRole requiredRole,
        bool expectedAllowed)
    {
        using var client = CreateActorClient(BusinessRole.ChiefExecutiveOfficer, AllowedDepartmentId);
        client.DefaultRequestHeaders.Add(
            TestInternalAuthenticationHandler.WorkflowScopesHeader,
            $"{assignedRole}|{AllowedDepartmentId}|{ScopeGroupId}");

        using var allowed = await client.GetAsync(WorkflowPath(requiredRole, AllowedDepartmentId));
        using var crossDepartment = await client.GetAsync(WorkflowPath(requiredRole, OtherDepartmentId));

        Assert.Equal(expectedAllowed ? HttpStatusCode.OK : HttpStatusCode.NotFound, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossDepartment.StatusCode);
    }

    private HttpClient CreateActorClient(BusinessRole role, params Guid[] departments)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, role.ToString());
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.TenantHeader, TenantId.ToString());
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.ObjectHeader, ObjectId.ToString());
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.BusinessRoleHeader, role.ToString());
        if (departments.Length > 0)
        {
            client.DefaultRequestHeaders.Add(
                TestInternalAuthenticationHandler.DepartmentsHeader,
                string.Join(',', departments));
        }

        return client;
    }

    private static string ResourcePath(Guid departmentId, string capability) =>
        $"/api/v1/wp2-authorization-probe/departments/{departmentId}/{capability}/{ResourceId}";

    private static string WorkflowPath(WorkflowApplicationRole role, Guid departmentId) =>
        $"/api/v1/wp2-authorization-probe/workflow/{role}/departments/{departmentId}/{ResourceId}";

    private static bool IsDepartmentScoped(string capability) =>
        capability is InternalCapabilities.CareerApplicationRead or InternalCapabilities.ServiceRequestRead;

    private static void AddIfPresent(HttpClient client, string name, string? value)
    {
        if (value is not null)
        {
            client.DefaultRequestHeaders.Add(name, value);
        }
    }
}
