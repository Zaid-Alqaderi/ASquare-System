using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace A.Square.PublicApi.Modules.Submissions.Api;

internal static class SubmissionRequestGuard
{
    public const string IdempotencyHeader = "Idempotency-Key";
    public const string TurnstileHeader = "X-ASQ-Turnstile-Token";

    public static Guid ReadIdempotencyKey(HttpRequest request)
    {
        if (!request.Headers.TryGetValue(IdempotencyHeader, out var values) || values.Count != 1)
        {
            throw SubmissionException.Validation("The idempotency key is invalid.");
        }

        return IdempotencyKeys.ParseUuidV4(values.ToString());
    }

    public static string ReadTurnstileToken(HttpRequest request)
    {
        if (!request.Headers.TryGetValue(TurnstileHeader, out var values))
        {
            throw SubmissionException.Validation("The Turnstile token is invalid.");
        }

        return TurnstileTokens.ParseSingle(values);
    }

    public static void ApplyRequestSizeLimit(HttpContext httpContext, long limit)
    {
        var feature = httpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
        {
            feature.MaxRequestBodySize = limit;
        }
    }

    public static string PartitionKey(HttpContext httpContext, IClientPartitionHasher hasher)
    {
        var address = httpContext.Connection.RemoteIpAddress?.ToString();
        return hasher.Hash(address);
    }
}
