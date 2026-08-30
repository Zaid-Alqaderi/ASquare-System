using Microsoft.Net.Http.Headers;

namespace A.Square.PublicApi.Modules.Departments.Api;

internal static class PublicReadCacheHeaders
{
    public static CacheControlHeaderValue ForSharedMaxAge(TimeSpan sharedMaxAge) =>
        new()
        {
            Public = true,
            MaxAge = TimeSpan.Zero,
            SharedMaxAge = sharedMaxAge,
            MustRevalidate = true,
        };
}
