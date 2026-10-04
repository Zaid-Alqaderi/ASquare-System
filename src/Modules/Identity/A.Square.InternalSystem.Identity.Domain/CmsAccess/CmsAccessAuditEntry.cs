namespace A.Square.InternalSystem.Identity.Domain.CmsAccess;

public static class CmsAccessOutcomes
{
    public const string Success = "Success";
    public const string Failure = "Failure";
}

/// <summary>Why a redemption failed. Logged internally only: the caller is always told the same thing.</summary>
public static class CmsAccessFailureReasons
{
    public const string NotFound = "not_found";
    public const string Expired = "expired";
    public const string AlreadyUsed = "already_used";

    public static readonly IReadOnlyList<string> All = [NotFound, Expired, AlreadyUsed];
}

/// <summary>
/// One line of the CMS access audit log: every successful opening of the CMS and every failed attempt, in one stream.
/// It never holds a token: only the first eight characters of the hash, enough to correlate an attempt with a token
/// row and not enough to reconstruct anything.
/// </summary>
public sealed class CmsAccessAuditEntry
{
    public Guid Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    /// <see cref="CmsAccessOutcomes"/>
    public string Outcome { get; set; } = string.Empty;

    /// <summary>Who got in. Null on a failure (a failed token proves no identity).</summary>
    public Guid? EmployeeId { get; set; }

    public string TokenHashPrefix { get; set; } = string.Empty;

    /// <summary>The visitor's address as the CMS deployment forwarded it, else the caller's socket address.</summary>
    public string? SourceIp { get; set; }

    /// <summary>The socket address of the server that called the verify endpoint.</summary>
    public string? CallerIp { get; set; }

    /// <see cref="CmsAccessFailureReasons"/>; null on success.
    public string? FailureReason { get; set; }
}
