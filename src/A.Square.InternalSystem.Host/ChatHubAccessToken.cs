namespace A.Square.InternalSystem.Host;

/// <summary>
/// Resolves a SignalR hub bearer from the redacted pipeline Items bag or (fallback) query string.
/// Query-string tokens are honored only for <c>/hubs/chat</c>.
/// </summary>
internal static class ChatHubAccessToken
{
    public static bool TryGet(HttpContext context, out string? token)
    {
        token = null;
        if (!context.Request.Path.StartsWithSegments("/hubs/chat"))
        {
            return false;
        }

        if (context.Items.TryGetValue(ChatHubBearerRedactionMiddleware.HubBearerQueryItemKey, out var item)
            && item is string stored
            && !string.IsNullOrEmpty(stored))
        {
            token = stored;
            return true;
        }

        var accessToken = context.Request.Query["access_token"];
        if (!string.IsNullOrEmpty(accessToken))
        {
            token = accessToken;
            return true;
        }

        return false;
    }
}
