namespace A.Square.InternalSystem.Host.Configuration;

internal static class InternalFrontendOrigins
{
    public const string DefaultInternal = "http://localhost:3002";
    public const string DefaultMfa = "http://localhost:3001";

    public static string[] Resolve(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddOrigin(origins, configuration["Identity:InternalFrontendOrigin"], DefaultInternal);
        AddOrigin(origins, configuration["Identity:MfaFrontendOrigin"], DefaultMfa);

        if (environment.IsDevelopment())
        {
            foreach (var port in new[] { 3000, 3001, 3002, 5080, 8788 })
            {
                origins.Add($"http://localhost:{port}");
                origins.Add($"http://127.0.0.1:{port}");
            }
        }

        return [.. origins];
    }

    /// <summary>
    /// The public-site origin (<c>Cors:PublicSiteOrigin</c>), allowed for <c>/api/v1/cms/*</c> only.
    /// No default: an unset value grants nothing.
    /// </summary>
    public static string[] ResolvePublicSite(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var value = configuration["Cors:PublicSiteOrigin"]?.Trim().TrimEnd('/');
        return string.IsNullOrWhiteSpace(value) ? [] : [value];
    }

    private static void AddOrigin(HashSet<string> origins, string? configured, string fallback)
    {
        var value = configured?.Trim().TrimEnd('/');
        origins.Add(string.IsNullOrWhiteSpace(value) ? fallback : value);
    }
}
