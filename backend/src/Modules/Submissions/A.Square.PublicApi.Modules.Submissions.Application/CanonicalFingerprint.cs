using System.Security.Cryptography;
using System.Text;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class CanonicalFingerprint
{
    public static string CareerApplication(
        string opportunitySlug,
        string fullName,
        string email,
        string? coverNote,
        bool privacyConsent,
        string privacyPolicyVersion,
        InspectedUpload cv)
    {
        var builder = new StringBuilder();
        builder.Append("v").Append(FingerprintSchemaVersion.Current).Append('\n');
        builder.Append("career-application").Append('\n');
        builder.Append("opportunitySlug=").Append(opportunitySlug).Append('\n');
        builder.Append("fullName=").Append(fullName).Append('\n');
        builder.Append("email=").Append(email).Append('\n');
        builder.Append("coverNote=").Append(ScalarFieldNormalization.CanonicalNull(coverNote)).Append('\n');
        builder.Append("privacyConsent=").Append(privacyConsent ? "true" : "false").Append('\n');
        builder.Append("privacyPolicyVersion=").Append(privacyPolicyVersion).Append('\n');
        AppendFile(builder, "cv", cv);
        return Sha256Hex(builder.ToString());
    }

    public static string ServiceRequest(
        string departmentSlug,
        string? serviceSlug,
        string requesterName,
        string email,
        string? organization,
        string requestTitle,
        string detailedDescription,
        string? preferredTimeline,
        bool privacyConsent,
        string privacyPolicyVersion,
        IReadOnlyList<InspectedUpload> attachments)
    {
        var builder = new StringBuilder();
        builder.Append("v").Append(FingerprintSchemaVersion.Current).Append('\n');
        builder.Append("service-request").Append('\n');
        builder.Append("departmentSlug=").Append(departmentSlug).Append('\n');
        builder.Append("serviceSlug=").Append(ScalarFieldNormalization.CanonicalNull(serviceSlug)).Append('\n');
        builder.Append("requesterName=").Append(requesterName).Append('\n');
        builder.Append("email=").Append(email).Append('\n');
        builder.Append("organization=").Append(ScalarFieldNormalization.CanonicalNull(organization)).Append('\n');
        builder.Append("requestTitle=").Append(requestTitle).Append('\n');
        builder.Append("detailedDescription=").Append(detailedDescription).Append('\n');
        builder.Append("preferredTimeline=")
            .Append(ScalarFieldNormalization.CanonicalNull(preferredTimeline))
            .Append('\n');
        builder.Append("privacyConsent=").Append(privacyConsent ? "true" : "false").Append('\n');
        builder.Append("privacyPolicyVersion=").Append(privacyPolicyVersion).Append('\n');

        foreach (var attachment in SortAttachments(attachments))
        {
            AppendFile(builder, "attachment", attachment);
        }

        return Sha256Hex(builder.ToString());
    }

    public static IReadOnlyList<InspectedUpload> SortAttachments(IReadOnlyList<InspectedUpload> attachments)
    {
        return attachments
            .OrderBy(item => item.Sha256Hex, StringComparer.Ordinal)
            .ThenBy(item => item.SizeBytes)
            .ThenBy(item => item.DetectedContentType, StringComparer.Ordinal)
            .ThenBy(item => item.SanitizedFileName, StringComparer.Ordinal)
            .ToArray();
    }

    private static void AppendFile(StringBuilder builder, string prefix, InspectedUpload file)
    {
        builder.Append(prefix).Append(".filename=").Append(file.SanitizedFileName).Append('\n');
        builder.Append(prefix).Append(".mediaType=").Append(file.DetectedContentType).Append('\n');
        builder.Append(prefix).Append(".size=").Append(ScalarFieldNormalization.InvariantInt64(file.SizeBytes)).Append('\n');
        builder.Append(prefix).Append(".sha256=").Append(file.Sha256Hex).Append('\n');
    }

    private static string Sha256Hex(string canonical)
    {
        var bytes = Encoding.UTF8.GetBytes(canonical);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
