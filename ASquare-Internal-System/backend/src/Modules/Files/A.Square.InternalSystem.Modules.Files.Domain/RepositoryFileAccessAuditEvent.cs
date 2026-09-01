namespace A.Square.InternalSystem.Modules.Files.Domain;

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
        FileAuditOutcome outcome,
        Guid correlationId,
        DateTimeOffset accessedAt)
    {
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

    public FileAuditOutcome Outcome { get; private set; }

    public Guid CorrelationId { get; private set; }

    public DateTimeOffset AccessedAt { get; private set; }
}
