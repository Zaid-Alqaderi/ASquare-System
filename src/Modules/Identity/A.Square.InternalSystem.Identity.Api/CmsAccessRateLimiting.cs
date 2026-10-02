using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Identity.Api;

public static class CmsAccessRateLimitingPolicyNames
{
    /// <summary>Issuing an opening token: per signed-in employee.</summary>
    public const string Issue = "cms-access-issue";

    /// <summary>The server-to-server verify (opening-token redeem) call: per source (socket) address.</summary>
    public const string Verify = "cms-token-verify";

    /// <summary>
    /// Express page-gate / session introspection: per source address. Much higher than verify — every CMS page
    /// hop may ask once, and must not starve opening-token redemption.
    /// </summary>
    public const string Validate = "cms-token-validate";
}

public sealed class CmsAccessRateLimitingOptions
{
    public const string SectionName = "Website:Cms:RateLimiting";

    /// <summary>Opening the CMS is one click: a person never legitimately needs more than a handful of tokens.</summary>
    public int IssueLimitPerUser { get; set; } = 5;

    public int IssueWindowSeconds { get; set; } = 300;

    /// <summary>Generous for the one legitimate caller (the CMS deployment), tight enough to blunt guessing.</summary>
    public int VerifyLimitPerSourceIp { get; set; } = 20;

    public int VerifyWindowSeconds { get; set; } = 60;

    /// <summary>Page-gate validation is frequent (Express → Host on CMS navigations). Keep verify's limit separate.</summary>
    public int ValidateLimitPerSourceIp { get; set; } = 600;

    public int ValidateWindowSeconds { get; set; } = 60;
}

internal abstract class CmsAccessRateLimiterPolicy(IOptions<CmsAccessRateLimitingOptions> options) : IRateLimiterPolicy<string>
{
    protected CmsAccessRateLimitingOptions Settings => options.Value;

    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected { get; } = static async (context, cancellationToken) =>
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.ContentType = "application/problem+json";
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value)
            ? Math.Max(1, (int)Math.Ceiling(value.TotalSeconds))
            : 60;
        response.Headers.RetryAfter = retryAfter.ToString(CultureInfo.InvariantCulture);
        await response.WriteAsJsonAsync(
            new
            {
                type = "https://httpstatuses.com/429",
                title = "ASQ-RATE-LIMITED",
                status = StatusCodes.Status429TooManyRequests,
                detail = "Too many requests. Please wait and try again.",
                traceId = context.HttpContext.TraceIdentifier,
            },
            cancellationToken);
    };

    public abstract RateLimitPartition<string> GetPartition(HttpContext httpContext);

    protected static RateLimitPartition<string> Window(string key, int permits, int seconds) =>
        RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, permits),
                Window = TimeSpan.FromSeconds(Math.Max(1, seconds)),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
}

internal sealed class CmsAccessIssueRateLimiterPolicy(IOptions<CmsAccessRateLimitingOptions> options)
    : CmsAccessRateLimiterPolicy(options)
{
    public override RateLimitPartition<string> GetPartition(HttpContext httpContext)
    {
        var employee = httpContext.User.FindFirstValue("sub") ?? httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var key = employee is null
            ? $"ip:{httpContext.Connection.RemoteIpAddress}"
            : $"employee:{employee}";
        return Window(key, Settings.IssueLimitPerUser, Settings.IssueWindowSeconds);
    }
}

internal sealed class CmsTokenVerifyRateLimiterPolicy(IOptions<CmsAccessRateLimitingOptions> options)
    : CmsAccessRateLimiterPolicy(options)
{
    public override RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        Window($"ip:{httpContext.Connection.RemoteIpAddress}", Settings.VerifyLimitPerSourceIp, Settings.VerifyWindowSeconds);
}

internal sealed class CmsTokenValidateRateLimiterPolicy(IOptions<CmsAccessRateLimitingOptions> options)
    : CmsAccessRateLimiterPolicy(options)
{
    public override RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        Window(
            $"validate-ip:{httpContext.Connection.RemoteIpAddress}",
            Settings.ValidateLimitPerSourceIp,
            Settings.ValidateWindowSeconds);
}

public static class CmsAccessRateLimitingServiceCollectionExtensions
{
    public static IServiceCollection AddCmsAccessRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<CmsAccessRateLimitingOptions>()
            .Bind(configuration.GetSection(CmsAccessRateLimitingOptions.SectionName));
        services.AddRateLimiter(options =>
        {
            options.AddPolicy<string, CmsAccessIssueRateLimiterPolicy>(CmsAccessRateLimitingPolicyNames.Issue);
            options.AddPolicy<string, CmsTokenVerifyRateLimiterPolicy>(CmsAccessRateLimitingPolicyNames.Verify);
            options.AddPolicy<string, CmsTokenValidateRateLimiterPolicy>(CmsAccessRateLimitingPolicyNames.Validate);
        });
        return services;
    }
}
