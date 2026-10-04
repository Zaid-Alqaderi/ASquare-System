namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class SubmissionReferenceCodes
{
    public const string Prefix = "ASQ";

    /// <summary>
    /// Crockford Base32 alphabet (excludes I, L, O, U).
    /// </summary>
    public const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public const string Format = "ASQ-XXXX-XXXX-XXXX-XXXX";

    public const string DatabaseCheckPattern =
        "^ASQ-[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$";
}
