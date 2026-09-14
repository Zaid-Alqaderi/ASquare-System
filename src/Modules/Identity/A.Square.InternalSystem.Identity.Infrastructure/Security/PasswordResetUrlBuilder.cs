using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.Extensions.Configuration;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

internal sealed class PasswordResetUrlBuilder(IConfiguration configuration) : IPasswordResetUrlBuilder
{
    public const string OriginConfigurationKey = "Identity:HumanIdentityWorkerOrigin";
    public const string DefaultOrigin = "http://localhost:8787";

    public string Build(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        var origin = configuration[OriginConfigurationKey];
        if (string.IsNullOrWhiteSpace(origin))
        {
            origin = DefaultOrigin;
        }

        return $"{origin.TrimEnd('/')}/api/reset-password/validate?token={Uri.EscapeDataString(rawToken)}";
    }
}
