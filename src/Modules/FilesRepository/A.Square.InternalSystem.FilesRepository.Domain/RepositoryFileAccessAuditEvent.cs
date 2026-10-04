namespace A.Square.InternalSystem.FilesRepository.Domain;

public sealed class RepositoryFileAccessAuditEvent
{
    private RepositoryFileAccessAuditEvent()
    {
    }

    public RepositoryFileAccessAuditEvent(
        Guid id,
        Guid repositoryFileId,
        Guid repositoryFileVersionId,
        Guid actorEmployeeId,
        string outcome,
        Guid correlationId,
        DateTimeOffset accessedAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An audit event id is required.", nameof(id));
        }

        if (!FileAccessAuditOutcomes.All.Contains(outcome))
        {
            throw new ArgumentException("Outcome is invalid.", nameof(outcome));
        }

        Id = id;
        RepositoryFileId = repositoryFileId;
        RepositoryFileVersionId = repositoryFileVersionId;
        ActorEmployeeId = actorEmployeeId;
        Outcome = outcome;
        CorrelationId = correlationId;
        AccessedAt = accessedAt;
    }

    public Guid Id { get; private set; }

    public Guid RepositoryFileId { get; private set; }

    public Guid RepositoryFileVersionId { get; private set; }

    public Guid ActorEmployeeId { get; private set; }

    public string Outcome { get; private set; } = null!;

    public Guid CorrelationId { get; private set; }

    public DateTimeOffset AccessedAt { get; private set; }
}
