using A.Square.InternalSystem.Identity.Application;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal static class MfaPendingProofKeyFiles
{
    public static (string? PrivatePem, string? PublicPem) TryRead()
    {
        return (ReadIfExists(MfaPendingProof.PrivateKeyRelativePath), ReadIfExists(MfaPendingProof.PublicKeyRelativePath));
    }

    private static string? ReadIfExists(string relativePath)
    {
        var path = FindFromAncestors(relativePath);
        return path is null ? null : File.ReadAllText(path);
    }

    private static string? FindFromAncestors(string relativePath)
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                var candidate = Path.Combine(directory.FullName, relativePath);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }

                directory = directory.Parent;
            }
        }

        return null;
    }
}
