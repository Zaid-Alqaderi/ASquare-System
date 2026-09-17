namespace A.Square.InternalSystem.Host.Configuration;

internal static class InternalFrontendOrigins
{
    public const string Default = "http://localhost:3000";

    public static string[] Resolve(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var configured = configuration["Identity:InternalFrontendOrigin"]?.Trim().TrimEnd('/');
        origins.Add(string.IsNullOrWhiteSpace(configured) ? Default : configured);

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
}
