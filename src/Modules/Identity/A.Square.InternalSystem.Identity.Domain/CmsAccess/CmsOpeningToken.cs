namespace A.Square.InternalSystem.Identity.Domain.CmsAccess;

/// <summary>
/// The one-time relay token that carries an employee from the internal panel to the CMS deployment. Only its SHA-256
/// hash is stored (the raw value is 128 bits from a CSPRNG and is never persisted). It lives for seconds and works once.
/// Rows are kept afterwards: records are never hard-deleted.
/// </summary>
public sealed class CmsOpeningToken
{
    public Guid Id { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public Guid EmployeeId { get; set; }

    public DateTimeOffset IssuedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Address of the employee's browser when the token was issued.</summary>
    public string? IssuedIp { get; set; }

    /// <summary>Set the moment the CMS deployment redeemed it (one atomic UPDATE). Null while unused.</summary>
    public DateTimeOffset? UsedAt { get; set; }
}
