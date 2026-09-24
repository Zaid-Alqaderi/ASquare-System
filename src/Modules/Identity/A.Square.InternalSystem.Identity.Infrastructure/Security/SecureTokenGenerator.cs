using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal sealed class SecureTokenGenerator : ISecureTokenGenerator, ISessionTokenProvider
{
    public string Generate() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        .TrimEnd('=')
        .Replace('+', '-')
        .Replace('/', '_');

    public string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
    }

    (string Token, string TokenHash) ISessionTokenProvider.Create()
    {
        var token = Generate();
        return (token, Hash(token));
    }
}
