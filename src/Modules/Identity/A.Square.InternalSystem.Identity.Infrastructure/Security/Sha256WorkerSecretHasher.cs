using System.Security.Cryptography;
using System.Text;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal sealed class Sha256WorkerSecretHasher : IWorkerSecretHasher
{
    public string Hash(string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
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
