using System.Net;
using A.Square.InternalSystem.Email;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal sealed class ActivationEmailSender(IEmailSender email) : IActivationEmailSender
{
    public Task SendAsync(
        string toEmail,
        string activationUrl,
        TimeSpan lifetime,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(activationUrl);

        var minutes = Math.Max(1, (int)Math.Round(lifetime.TotalMinutes));
        var encodedUrl = WebUtility.HtmlEncode(activationUrl);
        return email.SendAsync(
            new EmailMessage
            {
                ToEmail = toEmail,
                Subject = "Activate your A Square account",
                TextBody =
                    $"Activate your A Square account. This link expires in {minutes} minutes.{Environment.NewLine}{Environment.NewLine}{activationUrl}",
                HtmlBody =
                    $"<p>Activate your A Square account. This link expires in {minutes} minutes.</p><p><a href=\"{encodedUrl}\">Activate account</a></p>",
            },
            cancellationToken);
    }
}
