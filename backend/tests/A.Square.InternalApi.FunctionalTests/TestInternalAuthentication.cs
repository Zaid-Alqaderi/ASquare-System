using System.Security.Claims;
using System.Text.Encodings.Web;
using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Host;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalApi.FunctionalTests;

internal sealed class TestInternalAuthenticationAdapter : IInternalAuthenticationAdapter
{
    internal const string TenantClaim = "asquare:test:tenant";
    internal const string ObjectClaim = "asquare:test:object";
    internal const string BusinessRoleClaim = "asquare:test:business-role";
    internal const string DepartmentClaim = "asquare:test:department";
    internal const string WorkflowScopeClaim = "asquare:test:workflow-scope";
    internal const string GroupOverageClaim = "asquare:test:group-overage";
    internal const string CommitteeClaim = "asquare:test:committee";

    public string ProviderName => "functional-test-only";

    public ValueTask<InternalActor?> ResolveActorAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (principal.HasClaim(GroupOverageClaim, "true")
            || !TryGetSingle(principal, TenantClaim, out var tenantValue)
            || !Guid.TryParse(tenantValue, out var tenantId)
            || !TryGetSingle(principal, ObjectClaim, out var objectValue)
            || !Guid.TryParse(objectValue, out var objectId)
            || !TryGetSingle(principal, BusinessRoleClaim, out var roleValue)
            || !Enum.TryParse<BusinessRole>(roleValue, false, out var role)
            || !Enum.IsDefined(role))
        {
            return ValueTask.FromResult<InternalActor?>(null);
        }

        var departments = new List<Guid>();
        foreach (var value in principal.FindAll(DepartmentClaim).Select(claim => claim.Value))
        {
            if (!Guid.TryParse(value, out var departmentId))
            {
                return ValueTask.FromResult<InternalActor?>(null);
            }

            departments.Add(departmentId);
        }

        var scopes = new List<WorkflowCapabilityScope>();
        foreach (var value in principal.FindAll(WorkflowScopeClaim).Select(claim => claim.Value))
        {
            var parts = value.Split('|');
            if (parts.Length != 3
                || !Enum.TryParse<WorkflowApplicationRole>(parts[0], false, out var applicationRole)
                || !Enum.IsDefined(applicationRole)
                || !Guid.TryParse(parts[1], out var departmentId)
                || !Guid.TryParse(parts[2], out var scopeGroupId))
            {
                return ValueTask.FromResult<InternalActor?>(null);
            }

            scopes.Add(new WorkflowCapabilityScope(applicationRole, departmentId, scopeGroupId));
        }

        var isCommittee = principal.HasClaim(CommitteeClaim, "true");
        InternalActor.TryCreate(
            tenantId,
            objectId,
            principal.Identity?.Name,
            role,
            departments,
            scopes,
            out var actor,
            isCommittee);
        return ValueTask.FromResult(actor);
    }

    private static bool TryGetSingle(ClaimsPrincipal principal, string claimType, out string value)
    {
        var values = principal.FindAll(claimType).Select(claim => claim.Value).ToArray();
        value = values.Length == 1 ? values[0] : string.Empty;
        return values.Length == 1 && !string.IsNullOrWhiteSpace(value);
    }
}

internal sealed class TestInternalAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string SchemeName = "InternalFunctionalTest";
    internal const string IdentityHeader = "X-ASquare-Test-Identity";
    internal const string TenantHeader = "X-ASquare-Test-Tenant";
    internal const string ObjectHeader = "X-ASquare-Test-Object";
    internal const string BusinessRoleHeader = "X-ASquare-Test-Business-Role";
    internal const string DepartmentsHeader = "X-ASquare-Test-Departments";
    internal const string WorkflowScopesHeader = "X-ASquare-Test-Workflow-Scopes";
    internal const string GroupOverageHeader = "X-ASquare-Test-Group-Overage";
    internal const string CommitteeHeader = "X-ASquare-Test-Committee";
    internal const string ExpirationHeader = "X-ASquare-Test-Expiration";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(IdentityHeader, out var identity)
            || string.IsNullOrWhiteSpace(identity))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, identity.ToString()),
            new Claim(ClaimTypes.Name, "Internal functional test actor"),
        };
        AddSingleClaim(claims, TenantHeader, TestInternalAuthenticationAdapter.TenantClaim);
        AddSingleClaim(claims, TenantHeader, "tid");
        AddSingleClaim(claims, ObjectHeader, TestInternalAuthenticationAdapter.ObjectClaim);
        AddSingleClaim(claims, ObjectHeader, "oid");
        AddSingleClaim(claims, BusinessRoleHeader, TestInternalAuthenticationAdapter.BusinessRoleClaim);
        AddDelimitedClaims(claims, DepartmentsHeader, TestInternalAuthenticationAdapter.DepartmentClaim, ',');
        AddDelimitedClaims(claims, WorkflowScopesHeader, TestInternalAuthenticationAdapter.WorkflowScopeClaim, ';');
        AddSingleClaim(claims, GroupOverageHeader, TestInternalAuthenticationAdapter.GroupOverageClaim);
        AddSingleClaim(claims, CommitteeHeader, TestInternalAuthenticationAdapter.CommitteeClaim);
        AddSingleClaim(claims, ExpirationHeader, "exp");

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        var properties = new AuthenticationProperties();
        if (Request.Headers.TryGetValue(ExpirationHeader, out var expiration)
            && long.TryParse(expiration, out var unixSeconds))
        {
            properties.ExpiresUtc = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        }

        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, properties, SchemeName)));
    }

    private void AddSingleClaim(List<Claim> claims, string headerName, string claimType)
    {
        if (Request.Headers.TryGetValue(headerName, out var value))
        {
            claims.Add(new Claim(claimType, value.ToString()));
        }
    }

    private void AddDelimitedClaims(List<Claim> claims, string headerName, string claimType, char separator)
    {
        if (!Request.Headers.TryGetValue(headerName, out var header))
        {
            return;
        }

        foreach (var value in header.ToString().Split(separator, StringSplitOptions.RemoveEmptyEntries))
        {
            claims.Add(new Claim(claimType, value));
        }
    }
}
