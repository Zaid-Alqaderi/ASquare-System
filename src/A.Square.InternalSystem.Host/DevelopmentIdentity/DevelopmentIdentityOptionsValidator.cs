using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Host.DevelopmentIdentity;

internal sealed class DevelopmentIdentityOptionsValidator(IHostEnvironment environment)
    : IValidateOptions<DevelopmentIdentityOptions>
{
    public ValidateOptionsResult Validate(string? name, DevelopmentIdentityOptions options)
    {
        if (options.Enabled && !environment.IsDevelopment())
        {
            return ValidateOptionsResult.Fail(
                "DevelopmentIdentity:Enabled can only be true when ASPNETCORE_ENVIRONMENT is exactly Development.");
        }

        if (string.IsNullOrWhiteSpace(options.EmployeeNumberHeaderName))
        {
            return ValidateOptionsResult.Fail(
                "DevelopmentIdentity:EmployeeNumberHeaderName must be a non-empty header name.");
        }

        return ValidateOptionsResult.Success;
    }
}
