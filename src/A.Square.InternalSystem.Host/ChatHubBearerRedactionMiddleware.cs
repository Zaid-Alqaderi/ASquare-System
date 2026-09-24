using Microsoft.AspNetCore.WebUtilities;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Moves hub bearer values out of the query string into HttpContext.Items and redacts the
/// query before authentication / logging can observe the raw credential.
/// </summary>
internal sealed class ChatHubBearerRedactionMiddleware(RequestDelegate next)
{
    internal const string HubBearerQueryItemKey = "asquare.chat.hub-bearer-query";

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/hubs/chat")
            && context.Request.Query.TryGetValue("access_token", out var bearerValues))
        {
            var bearer = bearerValues.FirstOrDefault();
            if (!string.IsNullOrEmpty(bearer))
            {
                context.Items[HubBearerQueryItemKey] = bearer;
                context.Request.QueryString = BuildRedactedQueryString(context.Request.QueryString.Value);
            }
        }

        await next(context);
    }

    internal static QueryString BuildRedactedQueryString(string? rawQuery)
    {
        if (string.IsNullOrEmpty(rawQuery))
        {
            return QueryString.Empty;
        }

        var parsed = QueryHelpers.ParseQuery(rawQuery);
        var pairs = new List<KeyValuePair<string, string>>();
        foreach (var pair in parsed)
        {
            if (string.Equals(pair.Key, "access_token", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var value in pair.Value)
            {
                pairs.Add(new KeyValuePair<string, string>(pair.Key, value ?? string.Empty));
            }
        }

        if (pairs.Count == 0)
        {
            return QueryString.Empty;
        }

        var builder = new QueryString();
        foreach (var pair in pairs)
        {
            builder = builder.Add(pair.Key, pair.Value);
        }

        return builder;
    }
}

internal static class ChatHubBearerRedactionApplicationBuilderExtensions
{
    public static IApplicationBuilder UseChatHubBearerRedaction(this IApplicationBuilder app) =>
        app.UseMiddleware<ChatHubBearerRedactionMiddleware>();
}
