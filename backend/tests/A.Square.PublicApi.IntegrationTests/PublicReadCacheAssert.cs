using System.Net.Http.Headers;

namespace A.Square.PublicApi.IntegrationTests;

internal static class PublicReadCacheAssert
{
    public static void SharedMaxAge(CacheControlHeaderValue? cacheControl, TimeSpan sharedMaxAge)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl.Public);
        Assert.Equal(TimeSpan.Zero, cacheControl.MaxAge);
        Assert.Equal(sharedMaxAge, cacheControl.SharedMaxAge);
        Assert.True(cacheControl.MustRevalidate);
        Assert.False(cacheControl.NoStore);
        Assert.False(cacheControl.NoCache);
    }
}
