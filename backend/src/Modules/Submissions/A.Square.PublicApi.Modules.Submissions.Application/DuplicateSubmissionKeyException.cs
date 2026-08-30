namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class DuplicateSubmissionKeyException : Exception
{
    public DuplicateSubmissionKeyException()
        : base("A submission with the same idempotency key already exists.")
    {
    }
}
