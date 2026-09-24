namespace A.Square.InternalSystem.Website.Submissions.Domain;

public sealed class CareerApplication
{
    public Guid Id { get; set; }

    public required string ReferenceCode { get; set; }

    public Guid IdempotencyKey { get; set; }

    public required string RequestFingerprint { get; set; }

    public Guid OpportunityId { get; set; }

    public required string ApplicantName { get; set; }

    public required string Email { get; set; }

    public string? Phone { get; set; }

    public string? CoverNote { get; set; }

    public required string SecurityStatus { get; set; }

    public string? BusinessStatus { get; set; }

    public long WorkflowVersion { get; set; }

    public DateTimeOffset PrivacyConsentAt { get; set; }

    public required string PrivacyPolicyVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
