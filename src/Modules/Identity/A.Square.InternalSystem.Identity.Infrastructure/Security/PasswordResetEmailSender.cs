using System.Net;
using A.Square.InternalSystem.Email;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal sealed class PasswordResetEmailSender(IEmailSender email) : IPasswordResetEmailSender
{
    public Task SendAsync(
        string toEmail,
        string resetUrl,
        TimeSpan lifetime,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(resetUrl);

        var minutes = Math.Max(1, (int)Math.Round(lifetime.TotalMinutes));
        var encodedUrl = WebUtility.HtmlEncode(resetUrl);
        return email.SendAsync(
            new EmailMessage
            {
                ToEmail = toEmail,
                Subject = "Reset your A Square password",
                TextBody =
                    $"Reset your A Square password. This link expires in {minutes} minutes.{Environment.NewLine}{Environment.NewLine}{resetUrl}",
                HtmlBody =
                    $"<p>Reset your A Square password. This link expires in {minutes} minutes.</p><p><a href=\"{encodedUrl}\">Reset password</a></p>",
            },
            cancellationToken);
    }
}
