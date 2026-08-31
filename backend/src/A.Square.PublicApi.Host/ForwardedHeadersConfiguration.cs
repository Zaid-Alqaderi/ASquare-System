using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.HttpOverrides;

namespace A.Square.PublicApi.Host;

internal static class ForwardedHeadersConfiguration
{
    private const string SectionName = "ForwardedHeaders";
    private const int MinimumIpv4PrefixLength = 24;
    private const int MinimumIpv6PrefixLength = 64;
    private const int Ipv4MappedPrefixLength = 96;

    private static readonly byte[] Ipv4MappedNetworkBytes =
        IPAddress.Parse("::ffff:0:0").GetAddressBytes();

    public static void Apply(
        ForwardedHeadersOptions options,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configuration);

        options.ForwardedHeaders =
            Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
            | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownProxies.Clear();
        options.KnownNetworks.Clear();

        AddKnownProxies(options, configuration.GetSection($"{SectionName}:KnownProxies"));
        AddKnownNetworks(options, configuration.GetSection($"{SectionName}:KnownNetworks"));
    }

    private static void AddKnownProxies(
        ForwardedHeadersOptions options,
        IConfigurationSection section)
    {
        foreach (var child in section.GetChildren())
        {
            var configuredValue = RequireValue(child, "proxy IP address");
            var address = ParseAddress(configuredValue, child.Path);
            if (address.IsIPv4MappedToIPv6)
            {
                throw new InvalidOperationException(
                    $"Configuration '{child.Path}' must not use an IPv4-mapped IPv6 address.");
            }

            EnsureCanonicalAddressText(configuredValue, address, child.Path);

            options.KnownProxies.Add(address);
            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                options.KnownProxies.Add(address.MapToIPv6());
            }
        }
    }

    private static void AddKnownNetworks(
        ForwardedHeadersOptions options,
        IConfigurationSection section)
    {
        foreach (var child in section.GetChildren())
        {
            var configuredValue = RequireValue(child, "proxy CIDR");
            var separator = configuredValue.LastIndexOf('/');
            if (separator <= 0
                || separator == configuredValue.Length - 1
                || separator != configuredValue.IndexOf('/'))
            {
                throw new InvalidOperationException(
                    $"Configuration '{child.Path}' must be a valid proxy CIDR.");
            }

            var addressText = configuredValue[..separator];
            var prefixText = configuredValue[(separator + 1)..];
            var address = ParseAddress(addressText, child.Path);
            if (!int.TryParse(
                    prefixText,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var prefixLength)
                || !string.Equals(
                    prefixText,
                    prefixLength.ToString(CultureInfo.InvariantCulture),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Configuration '{child.Path}' must use a canonical decimal prefix length.");
            }

            var minimumPrefixLength = address.AddressFamily switch
            {
                AddressFamily.InterNetwork => MinimumIpv4PrefixLength,
                AddressFamily.InterNetworkV6 => MinimumIpv6PrefixLength,
                _ => throw new InvalidOperationException(
                    $"Configuration '{child.Path}' must use IPv4 or IPv6."),
            };
            var maximumPrefixLength = address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;

            if (prefixLength < minimumPrefixLength || prefixLength > maximumPrefixLength)
            {
                throw new InvalidOperationException(
                    $"Configuration '{child.Path}' must use a narrow prefix between "
                    + $"/{minimumPrefixLength} and /{maximumPrefixLength}.");
            }

            if (OverlapsIpv4MappedRange(address, prefixLength))
            {
                throw new InvalidOperationException(
                    $"Configuration '{child.Path}' must not overlap the IPv4-mapped IPv6 range "
                    + "::ffff:0:0/96.");
            }

            EnsureCanonicalAddressText(addressText, address, child.Path);

            if (!IsNetworkAddress(address, prefixLength))
            {
                throw new InvalidOperationException(
                    $"Configuration '{child.Path}' must specify the canonical network address for its prefix.");
            }

            options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(address, prefixLength));
            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                options.KnownNetworks.Add(
                    new Microsoft.AspNetCore.HttpOverrides.IPNetwork(address.MapToIPv6(), prefixLength + 96));
            }
        }
    }

    private static string RequireValue(IConfigurationSection section, string description)
    {
        var value = section.Value;
        if (string.IsNullOrWhiteSpace(value)
            || !string.Equals(value, value.Trim(), StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Configuration '{section.Path}' must contain one canonical {description}.");
        }

        return value;
    }

    private static IPAddress ParseAddress(string value, string configurationPath)
    {
        if (!IPAddress.TryParse(value, out var address)
            || address.AddressFamily is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6))
        {
            throw new InvalidOperationException(
                $"Configuration '{configurationPath}' must contain a valid IPv4 or IPv6 address.");
        }

        return address;
    }

    private static void EnsureCanonicalAddressText(
        string value,
        IPAddress address,
        string configurationPath)
    {
        var isCanonical = address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsCanonicalIpv4(value, address),
            AddressFamily.InterNetworkV6 => string.Equals(
                value,
                address.ToString(),
                StringComparison.OrdinalIgnoreCase),
            _ => false,
        };

        if (!isCanonical)
        {
            throw new InvalidOperationException(
                $"Configuration '{configurationPath}' must use canonical IP address spelling.");
        }
    }

    private static bool IsCanonicalIpv4(string value, IPAddress parsedAddress)
    {
        var components = value.Split('.');
        if (components.Length != 4)
        {
            return false;
        }

        Span<byte> octets = stackalloc byte[4];
        for (var index = 0; index < components.Length; index++)
        {
            var component = components[index];
            if (component.Length == 0
                || (component.Length > 1 && component[0] == '0')
                || component.Any(character => character is < '0' or > '9')
                || !byte.TryParse(
                    component,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out octets[index]))
            {
                return false;
            }
        }

        return parsedAddress.GetAddressBytes().AsSpan().SequenceEqual(octets);
    }

    private static bool OverlapsIpv4MappedRange(IPAddress address, int prefixLength)
    {
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return false;
        }

        var comparedPrefixLength = Math.Min(prefixLength, Ipv4MappedPrefixLength);
        return PrefixMatches(
            address.GetAddressBytes(),
            Ipv4MappedNetworkBytes,
            comparedPrefixLength);
    }

    private static bool PrefixMatches(
        ReadOnlySpan<byte> left,
        ReadOnlySpan<byte> right,
        int prefixLength)
    {
        var fullBytes = prefixLength / 8;
        if (!left[..fullBytes].SequenceEqual(right[..fullBytes]))
        {
            return false;
        }

        var remainingBits = prefixLength % 8;
        if (remainingBits == 0)
        {
            return true;
        }

        var mask = (byte)(0xff << (8 - remainingBits));
        return (left[fullBytes] & mask) == (right[fullBytes] & mask);
    }

    private static bool IsNetworkAddress(IPAddress address, int prefixLength)
    {
        var bytes = address.GetAddressBytes();
        var fullBytes = prefixLength / 8;
        var remainingBits = prefixLength % 8;

        if (remainingBits != 0)
        {
            var hostMask = (byte)(0xff >> remainingBits);
            if ((bytes[fullBytes] & hostMask) != 0)
            {
                return false;
            }

            fullBytes++;
        }

        for (var index = fullBytes; index < bytes.Length; index++)
        {
            if (bytes[index] != 0)
            {
                return false;
            }
        }

        return true;
    }
}
