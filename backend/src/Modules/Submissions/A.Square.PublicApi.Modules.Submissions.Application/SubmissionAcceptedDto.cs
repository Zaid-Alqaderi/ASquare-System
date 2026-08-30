namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed record SubmissionAcceptedDto(
    string ReferenceCode,
    DateTimeOffset SubmittedAt,
    string ReceiptMessage);
