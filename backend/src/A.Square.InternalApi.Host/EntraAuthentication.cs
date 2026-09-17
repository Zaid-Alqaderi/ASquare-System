using System.Security.Claims;
using A.Square.InternalApi.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace A.Square.InternalApi.Host;

public sealed class EntraAuthenticationOptions
{
    public const string SectionName = "InternalAuthentication";

    public string Authority { get; init; } = string.Empty;
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public IReadOnlyList<string> MemberGroupObjectIds { get; init; } = [];
    public IReadOnlyList<EntraWorkflowGroupMapping> WorkflowGroupMappings { get; init; } = [];
}

public sealed class EntraWorkflowGroupMapping
{
    public string GroupObjectId { get; init; } = string.Empty;
    public WorkflowApplicationRole ApplicationRole { get; init; }
    public Guid DepartmentId { get; init; }
}

public static class EntraAuthenticationServiceCollectionExtensions
{
    public static bool AddConfiguredEntraAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(EntraAuthenticationOptions.SectionName).Get<EntraAuthenticationOptions>();
        if (!IsConfigured(options)) return false;

        services.AddSingleton(options!);
        services.AddSingleton<IInternalAuthenticationAdapter, EntraInternalAuthenticationAdapter>();
        services.AddAuthentication(authentication =>
            {
                authentication.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                authentication.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(jwt =>
            {
                jwt.Authority = options!.Authority;
                jwt.Audience = options.Audience;
                jwt.RequireHttpsMetadata = true;
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = options.Issuer,
                    ValidAudience = options.Audience,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                };
            });
        return true;
    }

    private static bool IsConfigured(EntraAuthenticationOptions? options) =>
        options is not null
        && Uri.TryCreate(options.Authority, UriKind.Absolute, out var authority)
        && authority.Scheme == Uri.UriSchemeHttps
        && Uri.TryCreate(options.Issuer, UriKind.Absolute, out var issuer)
        && issuer.Scheme == Uri.UriSchemeHttps
        && !string.IsNullOrWhiteSpace(options.Audience)
        && (options.MemberGroupObjectIds.Count > 0 || options.WorkflowGroupMappings.Count > 0)
        && options.MemberGroupObjectIds.All(group => Guid.TryParseExact(group, "D", out _))
        && options.WorkflowGroupMappings.All(mapping =>
            Guid.TryParseExact(mapping.GroupObjectId, "D", out _)
            && mapping.DepartmentId != Guid.Empty
            && Enum.IsDefined(mapping.ApplicationRole));
}

internal sealed class EntraInternalAuthenticationAdapter(EntraAuthenticationOptions options) : IInternalAuthenticationAdapter
{
    public string ProviderName => "Microsoft Entra ID";

    public ValueTask<InternalActor?> ResolveActorAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (principal.FindAll("_claim_names").Any(claim => claim.Value.Contains("groups", StringComparison.OrdinalIgnoreCase))
            || principal.HasClaim("hasgroups", "true"))
        {
            return ValueTask.FromResult<InternalActor?>(null);
        }

        if (!TryGuid(principal, "tid", out var tenantId) || !TryGuid(principal, "oid", out var objectId))
        {
            return ValueTask.FromResult<InternalActor?>(null);
        }

        var roleValue = Single(principal, "asq:business-role") ?? Single(principal, "business_role");
        if (!Enum.TryParse<BusinessRole>(roleValue, false, out var businessRole) || !Enum.IsDefined(businessRole))
        {
            return ValueTask.FromResult<InternalActor?>(null);
        }

        var groups = principal.FindAll("groups").Select(claim => claim.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownGroups = options.MemberGroupObjectIds
            .Concat(options.WorkflowGroupMappings.Select(mapping => mapping.GroupObjectId))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (groups.Count == 0 || !groups.Any(knownGroups.Contains))
        {
            return ValueTask.FromResult<InternalActor?>(null);
        }

        var roleClaims = principal.FindAll("roles").Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
        var scopes = options.WorkflowGroupMappings
            .Where(mapping => groups.Contains(mapping.GroupObjectId) && roleClaims.Contains(mapping.ApplicationRole.ToString()))
            .Select(mapping => new WorkflowCapabilityScope(mapping.ApplicationRole, mapping.DepartmentId, Guid.Parse(mapping.GroupObjectId)))
            .Distinct()
            .ToArray();
        var departments = scopes.Select(scope => scope.DepartmentId).ToHashSet();
        foreach (var claim in principal.FindAll("asq:department-id").Concat(principal.FindAll("department_id")))
        {
            if (!Guid.TryParseExact(claim.Value, "D", out var departmentId) || departmentId == Guid.Empty)
            {
                return ValueTask.FromResult<InternalActor?>(null);
            }

            departments.Add(departmentId);
        }
        var committee = bool.TryParse(Single(principal, "asq:committee"), out var committeeValue) && committeeValue;
        InternalActor.TryCreate(
            tenantId,
            objectId,
            Single(principal, "name") ?? Single(principal, ClaimTypes.Name),
            businessRole,
            departments,
            scopes,
            out var actor,
            committee);
        return ValueTask.FromResult(actor);
    }

    private static string? Single(ClaimsPrincipal principal, string type)
    {
        var values = principal.FindAll(type).Select(claim => claim.Value).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray();
        return values.Length == 1 ? values[0] : null;
    }

    private static bool TryGuid(ClaimsPrincipal principal, string type, out Guid value) =>
        Guid.TryParseExact(Single(principal, type), "D", out value) && value != Guid.Empty;
}
