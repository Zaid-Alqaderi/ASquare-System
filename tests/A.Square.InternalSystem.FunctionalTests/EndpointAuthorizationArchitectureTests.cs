using A.Square.InternalSystem.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// Deny-by-default guard for the whole HTTP surface. Endpoints are enumerated from <see cref="EndpointDataSource"/> of the
/// real host, so a route added by any module is checked without maintaining a path list. Lives beside the functional tests
/// because it needs the Host (the ArchitectureTests project references no host).
/// </summary>
[Collection(HostCollection.Name)]
public sealed class EndpointAuthorizationArchitectureTests(InternalSystemWebApplicationFactory factory)
{
    // Anonymous surface approved as of B-01. Anything else that opts out of authorization must be added here on purpose.
    // [DevelopmentOnly] endpoints are anonymous bootstrap tooling in Development and answer 404 in every other environment.
    private static readonly string[] ApprovedAnonymousEndpoints =
    [
        "GET /api/v1/site",
        "GET /api/v1/home",
        "GET /api/v1/contact",
        "GET /api/v1/submission-settings",
        "GET /api/v1/departments",
        "GET /api/v1/departments/{slug}",
        "GET /api/v1/career-opportunities",
        "GET /api/v1/career-opportunities/{slug}",
        "GET /api/v1/legal-documents/{kind}",
        "POST /api/v1/meeting-bookings",
        "POST /api/v1/service-requests",
        "POST /api/v1/career-opportunities/{slug}/applications",
        "POST /api/v1/session/establish",
        "POST /api/v1/session/logout",
        "GET /api/v1/me",
        "* /health/live",
        "* /health/ready",
        "POST /api/v1/activation/{employeeId:guid}",
        "GET /api/v1/employees",
        "POST /api/v1/employees",
        "GET /api/v1/employees/{employeeId:guid}",
        "PUT /api/v1/employees/{employeeId:guid}",
        "POST /api/v1/employees/{employeeId:guid}/suspend",
        "POST /api/v1/employees/{employeeId:guid}/reactivate",
        "POST /api/v1/employees/{employeeId:guid}/offboard",
    ];

    [Fact]
    public void Every_mapped_endpoint_declares_explicit_authorization_metadata()
    {
        var missing = MappedEndpoints()
            .Where(endpoint => !HasAuthorize(endpoint) && !IsAnonymous(endpoint))
            .Select(Describe)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            missing.Length == 0,
            "Endpoints without [Authorize]/RequireAuthorization or [AllowAnonymous]/AllowAnonymous():"
            + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void Anonymous_endpoints_are_exactly_the_approved_public_surface()
    {
        var actual = MappedEndpoints()
            .Where(IsAnonymous)
            .Select(Describe)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var expected = ApprovedAnonymousEndpoints.Order(StringComparer.Ordinal).ToArray();

        var unexpected = actual.Except(expected, StringComparer.Ordinal).ToArray();
        var missing = expected.Except(actual, StringComparer.Ordinal).ToArray();
        Assert.True(
            unexpected.Length == 0 && missing.Length == 0,
            "Newly anonymous: [" + string.Join("; ", unexpected) + "] No longer mapped/anonymous: [" + string.Join("; ", missing) + "]");
    }

    [Fact]
    public void Module_endpoints_named_by_B01_require_the_authenticated_internal_user_policy()
    {
        string[] moduleRoots =
        [
            "/api/v1/calendar", "/api/v1/vendors", "/api/v1/tasks", "/api/v1/files", "/api/v1/profiles", "/api/v1/employment",
        ];
        var offenders = MappedEndpoints()
            .Where(endpoint => moduleRoots.Any(root => Route(endpoint).StartsWith(root, StringComparison.Ordinal)))
            .Where(endpoint => !endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Any(data => data.Policy == InternalAuthorizationPolicies.AuthenticatedInternalUser))
            .Select(Describe)
            .ToArray();

        Assert.True(offenders.Length == 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public async Task Fallback_policy_denies_unauthenticated_callers_by_default()
    {
        var policies = factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();

        var fallback = await policies.GetFallbackPolicyAsync();

        Assert.NotNull(fallback);
        Assert.NotEmpty(fallback.Requirements);
    }

    private IEnumerable<RouteEndpoint> MappedEndpoints() =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

    private static bool HasAuthorize(Endpoint endpoint) => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0;

    private static bool IsAnonymous(Endpoint endpoint) => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

    private static string Route(RouteEndpoint endpoint) => "/" + (endpoint.RoutePattern.RawText ?? string.Empty).Trim('/');

    private static string Describe(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
        var verb = methods is { Count: > 0 } ? string.Join(',', methods.Order(StringComparer.Ordinal)) : "*";
        return $"{verb} {Route(endpoint)}";
    }
}
