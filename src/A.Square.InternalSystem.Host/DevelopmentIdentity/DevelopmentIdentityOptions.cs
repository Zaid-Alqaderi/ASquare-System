using System.ComponentModel.DataAnnotations;

namespace A.Square.InternalSystem.Host.DevelopmentIdentity;

/// <summary>
/// Host-local Development request-identity options. Removable when real authentication lands.
/// Disabled by default; must never be enabled outside the Development environment.
/// </summary>
public sealed class DevelopmentIdentityOptions
{
    public const string SectionName = "DevelopmentIdentity";

    public const string DefaultEmployeeNumberHeaderName = "X-Development-Employee-Number";

    /// <summary>
    /// When true (and only in Development), the Host replaces the fail-closed unauthenticated
    /// accessor with the Development employee-number adapter.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Header that carries exactly one active employee number. Never an employee UUID, email, or role.
    /// </summary>
    [Required]
    [MinLength(1)]
    public string EmployeeNumberHeaderName { get; set; } = DefaultEmployeeNumberHeaderName;
}
