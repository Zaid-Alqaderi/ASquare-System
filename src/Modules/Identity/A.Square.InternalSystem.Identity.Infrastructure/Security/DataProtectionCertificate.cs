using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

/// <summary>
/// D-038: outside Development, the Data Protection key ring is protected at rest with a certificate from a
/// Render secret file (a PKCS#12 / PFX file mounted on disk), not stored in plaintext XML — see
/// docs/security/data-protection-key-revocation.md for why. <c>DataProtection:CertificatePath</c> is the path
/// to that file; <c>DataProtection:CertificatePassword</c> is optional (a PFX without a private-key password).
/// </summary>
public static class DataProtectionCertificate
{
    public const string PathConfigurationKey = "DataProtection:CertificatePath";
    public const string PasswordConfigurationKey = "DataProtection:CertificatePassword";

    /// <summary>Loads the configured certificate, or <c>null</c> when <see cref="PathConfigurationKey"/> is unset.</summary>
    public static X509Certificate2? Resolve(IConfiguration? configuration)
    {
        var path = configuration?[PathConfigurationKey] ?? Environment.GetEnvironmentVariable(PathConfigurationKey);
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var password = configuration?[PasswordConfigurationKey]
            ?? Environment.GetEnvironmentVariable(PasswordConfigurationKey);
        return string.IsNullOrEmpty(password)
            ? X509CertificateLoader.LoadPkcs12FromFile(path, null)
            : X509CertificateLoader.LoadPkcs12FromFile(path, password);
    }
}
