using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Resend;

namespace A.Square.InternalSystem.Email;

public sealed class ResendEmailSender(
    IResend resend,
    IOptions<ResendOptions> options,
    IHostEnvironment environment,
    ILogger<ResendEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.ToEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.Subject);
        if (string.IsNullOrWhiteSpace(message.HtmlBody) && string.IsNullOrWhiteSpace(message.TextBody))
        {
            throw new ArgumentException("HtmlBody or TextBody must be supplied.", nameof(message));
        }

        var settings = options.Value;
        var recipient = ResolveRecipient(message.ToEmail, settings);
        await resend.EmailSendAsync(
            new Resend.EmailMessage
            {
                From = FormatFrom(settings),
                To = recipient,
                Subject = message.Subject,
                HtmlBody = message.HtmlBody,
                TextBody = message.TextBody,
            },
            cancellationToken);
    }

    private string ResolveRecipient(string actualRecipient, ResendOptions settings)
    {
        if (!environment.IsDevelopment())
        {
            return actualRecipient;
        }

        var developmentRecipient = settings.DevelopmentRecipient.Trim();
        logger.LogInformation(
            "Development email redirect: {OriginalRecipient} -> {DevelopmentRecipient}",
            actualRecipient,
            developmentRecipient);
        return developmentRecipient;
    }

    private static string FormatFrom(ResendOptions settings) =>
        string.IsNullOrWhiteSpace(settings.FromName)
            ? settings.FromEmail
            : $"{settings.FromName} <{settings.FromEmail}>";
}
