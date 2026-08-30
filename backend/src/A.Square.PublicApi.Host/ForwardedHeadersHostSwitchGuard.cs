namespace A.Square.PublicApi.Host;

internal static class ForwardedHeadersHostSwitchGuard
{
    internal const string EnvironmentVariableName =
        "ASPNETCORE_FORWARDEDHEADERS_ENABLED";

    public static void ThrowIfEnabled()
    {
        var configuredValue = Environment.GetEnvironmentVariable(EnvironmentVariableName);

        if (!string.Equals(configuredValue?.Trim(), "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new InvalidOperationException(
            $"The ASP.NET Core forwarded-header host switch '{EnvironmentVariableName}' is prohibited "
            + "because it bypasses the application's explicit trusted-proxy policy. Remove or disable "
            + $"'{EnvironmentVariableName}'. Configure trusted proxies only through "
            + "'ForwardedHeaders:KnownProxies' and 'ForwardedHeaders:KnownNetworks'.");
    }
}
