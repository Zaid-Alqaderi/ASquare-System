using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal static class MfaPendingProofKeyFiles
{
    /// <summary>
    /// Reads the key pair from <paramref name="keysDirectory"/> when it holds both files, otherwise falls back to the
    /// working-directory / base-directory ancestor lookup used by containers and IDE launches.
    /// </summary>
    public static (string? PrivatePem, string? PublicPem) TryRead(string? keysDirectory = null)
    {
        if (keysDirectory is not null)
        {
            var privatePath = PathIn(keysDirectory, MfaPendingProof.PrivateKeyRelativePath);
            var publicPath = PathIn(keysDirectory, MfaPendingProof.PublicKeyRelativePath);
            if (File.Exists(privatePath) && File.Exists(publicPath))
            {
                return (File.ReadAllText(privatePath), File.ReadAllText(publicPath));
            }
        }

        return (ReadIfExists(MfaPendingProof.PrivateKeyRelativePath), ReadIfExists(MfaPendingProof.PublicKeyRelativePath));
    }

    /// <summary>
    /// Development only: creates a fresh 2048-bit key pair in <paramref name="keysDirectory"/> so a clean checkout can
    /// boot. Refuses to overwrite anything, so a half-present pair is reported instead of silently replaced.
    /// </summary>
    public static (string PrivatePem, string PublicPem) GenerateDevelopmentKeyPair(string keysDirectory)
    {
        var privatePath = PathIn(keysDirectory, MfaPendingProof.PrivateKeyRelativePath);
        var publicPath = PathIn(keysDirectory, MfaPendingProof.PublicKeyRelativePath);
        if (File.Exists(privatePath) || File.Exists(publicPath))
        {
            throw new InvalidOperationException(
                $"Only one of '{privatePath}' and '{publicPath}' exists. Delete the stray file or restore the pair.");
        }

        using var rsa = RSA.Create(2048);
        var privatePem = rsa.ExportPkcs8PrivateKeyPem();
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();

        Directory.CreateDirectory(Path.GetDirectoryName(privatePath)!);
        WriteNew(privatePath, privatePem, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        WriteNew(
            publicPath,
            publicPem,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        return (privatePem, publicPem);
    }

    // The constants are "keys/<file>"; the pinned directory already is the keys folder.
    private static string PathIn(string keysDirectory, string relativePath) =>
        Path.Combine(keysDirectory, Path.GetFileName(relativePath));

    private static void WriteNew(string path, string contents, UnixFileMode mode)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = mode;
        }

        using var stream = new FileStream(path, options);
        using var writer = new StreamWriter(stream);
        writer.Write(contents);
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
