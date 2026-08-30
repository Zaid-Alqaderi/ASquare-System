namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class TurnstileTokens
{
    public const int MaxLength = 2048;

    public static string ParseSingle(IReadOnlyList<string?> values)
    {
        if (values.Count != 1)
        {
            throw SubmissionException.Validation("The Turnstile token is invalid.");
        }

        var token = values[0];
        if (string.IsNullOrWhiteSpace(token) || token.Length > MaxLength)
        {
            throw SubmissionException.Validation("The Turnstile token is invalid.");
        }

        return token;
    }
}
