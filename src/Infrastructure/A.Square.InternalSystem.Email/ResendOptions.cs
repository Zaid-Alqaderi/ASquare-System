namespace A.Square.InternalSystem.Email;

public sealed class ResendOptions
{
    public const string SectionName = "Resend";

    public string FromEmail { get; set; } = string.Empty;

    public string FromName { get; set; } = string.Empty;

    public string DevelopmentRecipient { get; set; } = string.Empty;
}
