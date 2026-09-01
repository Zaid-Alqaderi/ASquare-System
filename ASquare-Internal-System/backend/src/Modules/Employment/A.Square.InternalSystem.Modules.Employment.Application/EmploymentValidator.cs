using System.Net.Mail;
using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Application;

public sealed class EmploymentValidator
{
    private readonly EmploymentPolicy _policy;

    public EmploymentValidator(EmploymentPolicy policy)
    {
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        if (_policy.MaxEmployeeNumberLength <= 0
            || _policy.MaxDisplayNameLength <= 0
            || _policy.MaxWorkEmailLength <= 0
            || _policy.MaxJobTitleLength <= 0
            || _policy.MaxReasonLength <= 0
            || _policy.MaxRoleCodeLength <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(policy), "Employment input limits must be positive.");
        }
    }

    public (string EmployeeNumber, string DisplayName, string WorkEmail, DateTimeOffset HiredAt, string JobTitle) ValidateEmployee(
        string employeeNumber,
        string displayName,
        string workEmail,
        DateTimeOffset hiredAt,
        string jobTitle)
    {
        if (hiredAt == default)
        {
            throw new EmploymentValidationException("The hire date is required.");
        }

        var normalizedEmail = Normalize(workEmail, _policy.MaxWorkEmailLength, "work email");
        if (!MailAddress.TryCreate(normalizedEmail, out var address)
            || address is null
            || !string.Equals(address.Address, normalizedEmail, StringComparison.OrdinalIgnoreCase))
        {
            throw new EmploymentValidationException("The work email is invalid.");
        }

        return (
            Normalize(employeeNumber, _policy.MaxEmployeeNumberLength, "employee number"),
            Normalize(displayName, _policy.MaxDisplayNameLength, "display name"),
            normalizedEmail,
            hiredAt.ToUniversalTime(),
            Normalize(jobTitle, _policy.MaxJobTitleLength, "job title"));
    }

    public string ValidateJobTitle(string jobTitle) => Normalize(jobTitle, _policy.MaxJobTitleLength, "job title");

    public string ValidateReason(string reason, string label = "reason") => Normalize(reason, _policy.MaxReasonLength, label);

    public string ValidateRoleCode(string roleCode) => Normalize(roleCode, _policy.MaxRoleCodeLength, "role code");

    private static string Normalize(string value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new EmploymentValidationException($"The {label} is required.");
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength || normalized.Any(char.IsControl))
        {
            throw new EmploymentValidationException($"The {label} is invalid.");
        }

        return normalized;
    }
}
