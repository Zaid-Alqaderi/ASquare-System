namespace A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;

internal static class MfaOtpauth
{
    public const string Issuer = "A Square";

    public static string Build(string email, string formattedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(formattedSecret);
        var issuer = Uri.EscapeDataString(Issuer);
        var account = Uri.EscapeDataString(email);
        return $"otpauth://totp/{issuer}:{account}?secret={formattedSecret}&issuer={issuer}&algorithm=SHA1&digits=6&period=30";
    }
}
