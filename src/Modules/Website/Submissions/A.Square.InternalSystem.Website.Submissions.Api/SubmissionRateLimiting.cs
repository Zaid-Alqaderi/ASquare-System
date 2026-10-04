using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Website.Submissions.Api;

public static class SubmissionRateLimitingPolicyNames
{
    /// <summary>Public intake POSTs: career applications, service requests and meeting bookings.</summary>
    public const string PublicIntake = "submission-intake";
}

public sealed class SubmissionRateLimitingOptions
{
    public const string SectionName = "Submissions:RateLimiting";

    public int PermitLimit { get; set; } = 10;

    public int WindowSeconds { get; set; } = 60;
}

/// <summary>
/// Fixed-window limit per visitor for the public intake POSTs. Every public request reaches the Host through the
/// Main Website BFF, so the socket address is always the BFF's; the BFF forwards the visitor's address in
/// <see cref="ClientIpHeader"/> (validated as an IP address) and the limit is keyed on that, falling back to the socket.
/// Turnstile and idempotency keys remain the other layers of abuse protection.
/// </summary>
internal sealed class SubmissionIntakeRateLimiterPolicy(IOptions<SubmissionRateLimitingOptions> options)
    : IRateLimiterPolicy<string>
{
    public const string ClientIpHeader = "X-ASQ-Client-IP";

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
                detail = "Too many submissions. Please wait a moment and try again.",
                traceId = context.HttpContext.TraceIdentifier,
            },
            cancellationToken);
    };

    public RateLimitPartition<string> GetPartition(HttpContext httpContext)
    {
        var settings = options.Value;
        var permits = Math.Max(1, settings.PermitLimit);
        var window = TimeSpan.FromSeconds(Math.Max(1, settings.WindowSeconds));
        return RateLimitPartition.GetFixedWindowLimiter(
            VisitorKey(httpContext),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = window,
                QueueLimit = 0,
                AutoReplenishment = true,
            });
    }

    private static string VisitorKey(HttpContext context)
    {
        var forwarded = context.Request.Headers[ClientIpHeader].FirstOrDefault()?.Trim();
        if (!string.IsNullOrEmpty(forwarded) && IPAddress.TryParse(forwarded, out var address))
        {
            return address.ToString();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}

public static class SubmissionRateLimitingServiceCollectionExtensions
{
    public static IServiceCollection AddSubmissionRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SubmissionRateLimitingOptions>()
            .Bind(configuration.GetSection(SubmissionRateLimitingOptions.SectionName));
        services.AddRateLimiter(options =>
            options.AddPolicy<string, SubmissionIntakeRateLimiterPolicy>(SubmissionRateLimitingPolicyNames.PublicIntake));
        return services;
    }
}
