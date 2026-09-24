using System.Security.Cryptography;
using System.Text;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal sealed class HmacSha256MachineClientSecretHasher : IMachineClientSecretHasher
{
    private readonly byte[] _pepper;

    public HmacSha256MachineClientSecretHasher(string pepper)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pepper);
        _pepper = Encoding.UTF8.GetBytes(pepper);
    }

    public string Hash(string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        var bytes = HMACSHA256.HashData(_pepper, Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public bool AreEqual(string leftHash, string rightHash)
    {
        if (string.IsNullOrEmpty(leftHash) || string.IsNullOrEmpty(rightHash) || leftHash.Length != rightHash.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(leftHash),
            Encoding.UTF8.GetBytes(rightHash));
    }
}
