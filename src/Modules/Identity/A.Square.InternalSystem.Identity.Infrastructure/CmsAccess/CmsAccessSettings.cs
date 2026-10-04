using System.Net;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Identity.Infrastructure.CmsAccess;

/// <summary>Bound from <c>Website:Cms</c> (environment: <c>Website__Cms__Origin</c>, <c>Website__Cms__VerifyAllowedNetworks__0</c>).</summary>
public sealed class CmsAccessOptions
{
    public const string SectionName = "Website:Cms";

    /// <summary>Origin of the CMS deployment, for example https://cms.example.com. A deployment value, not a database field.</summary>
    public string? Origin { get; set; }

    /// <summary>CIDR networks (for example 10.0.0.0/8) that may call the verify endpoint. Empty means no network restriction.</summary>
    public string[] VerifyAllowedNetworks { get; set; } = [];

}

internal sealed class CmsAccessSettings(IOptions<CmsAccessOptions> options) : ICmsAccessSettings
{
    private readonly Lazy<(string? Origin, (IPAddress Network, int Bits)[] Networks)> _parsed = new(() => Parse(options.Value));

    public string? Origin => _parsed.Value.Origin;

    public bool IsCallerAllowed(IPAddress? caller)
    {
        var networks = _parsed.Value.Networks;
        if (networks.Length == 0)
        {
            return true;
        }

        if (caller is null)
        {
            return false;
        }

        var address = caller.IsIPv4MappedToIPv6 ? caller.MapToIPv4() : caller;
        return networks.Any(network => Contains(network.Network, network.Bits, address));
    }

    private static (string? Origin, (IPAddress, int)[] Networks) Parse(CmsAccessOptions settings)
    {
        string? origin = null;
        if (!string.IsNullOrWhiteSpace(settings.Origin)
            && Uri.TryCreate(settings.Origin.Trim(), UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https"
            && string.IsNullOrEmpty(uri.UserInfo))
        {
            origin = $"{uri.Scheme}://{uri.Authority}";
        }

        var networks = new List<(IPAddress, int)>();
        foreach (var entry in settings.VerifyAllowedNetworks.Where(value => !string.IsNullOrWhiteSpace(value)))
        {
            var parts = entry.Trim().Split('/');
            if (parts.Length == 2
                && IPAddress.TryParse(parts[0], out var network)
                && int.TryParse(parts[1], out var bits)
                && bits >= 0
                && bits <= network.GetAddressBytes().Length * 8)
            {
                networks.Add((network, bits));
            }
        }

        return (origin, networks.ToArray());
    }

    private static bool Contains(IPAddress network, int bits, IPAddress address)
    {
        var networkBytes = network.GetAddressBytes();
        var addressBytes = address.GetAddressBytes();
        if (networkBytes.Length != addressBytes.Length)
        {
            return false;
        }

        var fullBytes = bits / 8;
        for (var i = 0; i < fullBytes; i++)
        {
            if (networkBytes[i] != addressBytes[i])
            {
                return false;
            }
        }

        var remaining = bits % 8;
        if (remaining == 0)
        {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remaining));
        return (networkBytes[fullBytes] & mask) == (addressBytes[fullBytes] & mask);
    }
}
