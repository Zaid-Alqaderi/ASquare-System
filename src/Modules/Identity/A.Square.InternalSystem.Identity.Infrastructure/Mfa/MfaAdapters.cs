using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.AspNetCore.DataProtection;

namespace A.Square.InternalSystem.Identity.Infrastructure.Mfa;

internal sealed class DataProtectionMfaSecretProtector(IDataProtectionProvider provider) : IMfaSecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("A.Square.InternalSystem.Identity.MfaSecret");

    public string Protect(byte[] secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return Convert.ToBase64String(_protector.Protect(secret));
    }

    public byte[] Unprotect(string protectedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedSecret);
        return _protector.Unprotect(Convert.FromBase64String(protectedSecret));
    }
}

internal sealed class Rfc6238TotpProvider : ITotpProvider
{
    private const int SecretSize = 20;
    private const int Digits = 6;
    private const int PeriodSeconds = 30;
    private const int AllowedSkewSteps = 1;

    public byte[] CreateSecret() => RandomNumberGenerator.GetBytes(SecretSize);

    public string FormatSecret(byte[] secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return Base32Encode(secret);
    }

    public bool Verify(byte[] secret, string code, DateTimeOffset now)
    {
        if (secret is null || string.IsNullOrWhiteSpace(code) || code.Length != Digits)
        {
            return false;
        }

        if (!int.TryParse(code, out var provided))
        {
            return false;
        }

        var timestep = now.ToUnixTimeSeconds() / PeriodSeconds;
        for (var offset = -AllowedSkewSteps; offset <= AllowedSkewSteps; offset++)
        {
            if (Compute(secret, timestep + offset) == provided)
            {
                return true;
            }
        }

        return false;
    }

    private static int Compute(byte[] secret, long timestep)
    {
        Span<byte> counter = stackalloc byte[8];
        BitConverter.TryWriteBytes(counter, timestep);
        if (BitConverter.IsLittleEndian)
        {
            counter.Reverse();
        }

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(secret, counter, hash);
        var offset = hash[19] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];
        return binary % 1_000_000;
    }

    private static string Base32Encode(byte[] data)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var output = new char[(int)Math.Ceiling(data.Length / 5d) * 8];
        var index = 0;
        var buffer = 0;
        var bitsLeft = 0;
        foreach (var value in data)
        {
            buffer = (buffer << 8) | value;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                output[index++] = alphabet[(buffer >> (bitsLeft - 5)) & 31];
                bitsLeft -= 5;
            }
        }

        if (bitsLeft > 0)
        {
            output[index++] = alphabet[(buffer << (5 - bitsLeft)) & 31];
        }

        return new string(output, 0, index);
    }
}
