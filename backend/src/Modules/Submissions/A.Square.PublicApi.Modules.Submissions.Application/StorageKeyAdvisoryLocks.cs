using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Derives a deterministic signed 64-bit PostgreSQL advisory-lock identity from an opaque storage key.
/// Collisions only increase serialization; they never authorize unsafe delete/accept ordering.
/// </summary>
public static class StorageKeyAdvisoryLocks
{
    public static long Derive(string storageKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(storageKey));
        return BinaryPrimitives.ReadInt64BigEndian(hash.AsSpan(0, 8));
    }

    public static IReadOnlyList<long> DeriveSorted(IEnumerable<string> storageKeys)
    {
        return storageKeys
            .Select(Derive)
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
    }
}
