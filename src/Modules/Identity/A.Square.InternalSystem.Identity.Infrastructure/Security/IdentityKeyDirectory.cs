using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

/// <summary>
/// Where Identity keeps local key material: the Data Protection key ring (<c>data-protection/</c>) and the RSA
/// proof-signing key files. Both used to be resolved against the process working directory, so launching the Host from
/// the repository root, from its project folder or from an IDE produced different (and mutually unreadable) key rings.
/// The directory is now pinned: <c>Identity:KeysDirectory</c> when configured, otherwise <c>keys/</c> at the repository
/// root in Development. Every other environment keeps the working-directory behaviour.
/// </summary>
public static class IdentityKeyDirectory
{
    public const string ConfigurationKey = "Identity:KeysDirectory";
    public const string SolutionFileName = "A.Square.InternalSystem.slnx";

    /// <summary>Walks up from each start directory to the first folder containing the solution file.</summary>
    public static string? FindRepositoryRoot(params string?[] startDirectories)
    {
        ArgumentNullException.ThrowIfNull(startDirectories);
        foreach (var start in startDirectories)
        {
            if (string.IsNullOrWhiteSpace(start) || !Directory.Exists(start))
            {
                continue;
            }

            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        return null;
    }

    /// <summary>The pinned keys directory, or <c>null</c> when the caller should keep the working-directory lookup.</summary>
    internal static string? Resolve(IConfiguration? configuration, IHostEnvironment? environment)
    {
        var configured = configuration?[ConfigurationKey];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(configured.Trim());
        }

        if (environment?.IsDevelopment() != true)
        {
            return null;
        }

        var root = FindRepositoryRoot(Directory.GetCurrentDirectory(), AppContext.BaseDirectory, environment.ContentRootPath);
        return root is null ? null : Path.Combine(root, "keys");
    }
}
