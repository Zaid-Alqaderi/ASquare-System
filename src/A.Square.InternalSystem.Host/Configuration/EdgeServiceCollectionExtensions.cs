using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace A.Square.InternalSystem.Host.Configuration;

/// <summary>
/// Edge configuration (D-037/D-038): the Host is a private Render service reached through a Cloudflare tunnel,
/// so proxy headers are trusted only from Render's private network, never from a wildcard.
/// </summary>
internal static class EdgeServiceCollectionExtensions
{
    public const string TrustedProxyNetworksKey = "Edge:TrustedProxyNetworks";
    public const string CloudflareClientIpHeader = "CF-Connecting-IP";

    /// <summary>Render's private network. Override with <c>Edge:TrustedProxyNetworks</c> (CIDR list).</summary>
    public static readonly string[] DefaultTrustedProxyNetworks = ["10.0.0.0/8"];

    public static IServiceCollection AddInternalEdge(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        // Resolved lazily, when options are first built, so late configuration sources (e.g. test hosts) are seen.
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration, IHostEnvironment>((options, config, env) =>
        {
            var networks = ResolveTrustedNetworks(config, env);
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            // The client IP is Cloudflare's CF-Connecting-IP, not the socket address or an X-Forwarded-For chain.
            // Connection.RemoteIpAddress (used by rate limiting) is rewritten from it, only when the peer is trusted.
            options.ForwardedForHeaderName = CloudflareClientIpHeader;
            options.ForwardLimit = 1;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(network);
            }
        });

        services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));
        return services;
    }

    internal static IReadOnlyList<IPNetwork> ResolveTrustedNetworks(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration.GetSection(TrustedProxyNetworksKey).Get<string[]>();
        var cidrs = configured is { Length: > 0 } ? configured : DefaultTrustedProxyNetworks;

        var networks = new List<IPNetwork>();
        foreach (var cidr in cidrs)
        {
            if (!IPNetwork.TryParse(cidr.Trim(), out var network))
            {
                throw new InvalidOperationException($"{TrustedProxyNetworksKey} contains an invalid CIDR: '{cidr}'.");
            }

            if (network.BaseAddress.Equals(IPAddress.Any) && network.PrefixLength == 0
                || network.BaseAddress.Equals(IPAddress.IPv6Any) && network.PrefixLength == 0)
            {
                throw new InvalidOperationException($"{TrustedProxyNetworksKey} must not trust every address ('{cidr}').");
            }

            networks.Add(network);
        }

        if (environment.IsDevelopment())
        {
            networks.Add(IPNetwork.Parse("127.0.0.0/8"));
            networks.Add(IPNetwork.Parse("::1/128"));
        }

        return networks;
    }
}
