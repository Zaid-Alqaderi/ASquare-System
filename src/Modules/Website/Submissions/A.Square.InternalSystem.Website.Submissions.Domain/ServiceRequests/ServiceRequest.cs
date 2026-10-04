namespace A.Square.InternalSystem.Website.Submissions.Domain;

public sealed class ServiceRequest
{
    public Guid Id { get; set; }

    public required string ReferenceCode { get; set; }

    public Guid IdempotencyKey { get; set; }

    public required string RequestFingerprint { get; set; }

    public Guid DepartmentId { get; set; }

    public Guid? ServiceId { get; set; }

    public required string RequesterName { get; set; }

    public required string Email { get; set; }

    public string? Phone { get; set; }

    public string? Organization { get; set; }

    public required string RequestTitle { get; set; }

    public required string DetailedDescription { get; set; }

    public string? PreferredTimeline { get; set; }

    public string? BudgetRange { get; set; }

    public required string SecurityStatus { get; set; }

    public string? BusinessStatus { get; set; }

    public long WorkflowVersion { get; set; }

    public DateTimeOffset PrivacyConsentAt { get; set; }

    public required string PrivacyPolicyVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
