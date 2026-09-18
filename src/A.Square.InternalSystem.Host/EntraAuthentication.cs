using System.Security.Claims;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;

namespace A.Square.InternalSystem.Host;

public sealed class EntraAuthenticationOptions
{
    public const string SectionName = "InternalAuthentication";
    public string Authority { get; init; } = string.Empty;
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
}

public static class EntraAuthenticationServiceCollectionExtensions
{
    public static bool AddConfiguredEntraAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(EntraAuthenticationOptions.SectionName).Get<EntraAuthenticationOptions>();
        if (options is null || !Uri.TryCreate(options.Authority, UriKind.Absolute, out var authority) ||
            authority.Scheme != Uri.UriSchemeHttps || !Uri.TryCreate(options.Issuer, UriKind.Absolute, out var issuer) ||
            issuer.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(options.Audience))
        {
            return false;
        }

        services.AddSingleton(options);
        services.AddAuthentication(authentication =>
            {
                authentication.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                authentication.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(jwt =>
            {
                jwt.Authority = options.Authority;
                jwt.Audience = options.Audience;
                jwt.RequireHttpsMetadata = true;
                jwt.MapInboundClaims = false;
                var validationParameters = new TokenValidationParameters();
                validationParameters.ValidIssuer = options.Issuer;
                validationParameters.ValidAudience = options.Audience;
                validationParameters.ValidateIssuer = true;
                validationParameters.ValidateAudience = true;
                validationParameters.ValidateLifetime = true;
                validationParameters.ClockSkew = TimeSpan.FromMinutes(1);
                jwt.TokenValidationParameters = validationParameters;
                jwt.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (ChatHubAccessToken.TryGet(context.HttpContext, out var hubToken)
                            && !string.IsNullOrEmpty(hubToken))
                        {
                            context.Token = hubToken;
                        }

                        return Task.CompletedTask;
                    },
                };
            });
        return true;
    }
}

internal sealed class UnavailableAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());
}

internal sealed class HttpContextExternalRequestIdentityAccessor(IHttpContextAccessor httpContextAccessor) : IExternalRequestIdentityAccessor
{
    public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated is not true ||
            !Guid.TryParse(principal.FindFirstValue("tid"), out var tenantId) ||
            !Guid.TryParse(principal.FindFirstValue("oid"), out var objectId))
        {
            return ValueTask.FromResult(new ExternalRequestIdentity(false, null, null, null));
        }

        return ValueTask.FromResult(new ExternalRequestIdentity(
            true,
            "Microsoft Entra ID",
            tenantId.ToString("D"),
            objectId.ToString("D")));
    }
}
