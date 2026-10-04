namespace A.Square.InternalSystem.SharedAudit.Domain;

public static class SharedAuditOutcomes
{
    public const string Succeeded = "Succeeded";
    public const string Denied = "Denied";
}

public static class SharedAuditActorKinds
{
    public const string Employee = "Employee";
    public const string Worker = "Worker";
    public const string MachineClient = "MachineClient";

    public static readonly IReadOnlyList<string> All = [Employee, Worker, MachineClient];
}

public sealed class SharedAuditEvent
{
    private SharedAuditEvent()
    {
    }

    /// <summary>An audit event performed by an employee.</summary>
    public SharedAuditEvent(
        Guid id,
        DateTimeOffset occurredAt,
        Guid correlationId,
        Guid actorEmployeeId,
        string moduleCode,
        string actionCode,
        string resourceType,
        Guid? resourceId,
        string outcome,
        string? beforeSnapshot,
        string? afterSnapshot,
        int? snapshotSchemaVersion)
        : this(
            id,
            occurredAt,
            correlationId,
            SharedAuditActorKinds.Employee,
            actorEmployeeId,
            actorSubjectId: null,
            moduleCode,
            actionCode,
            resourceType,
            resourceId,
            outcome,
            beforeSnapshot,
            afterSnapshot,
            snapshotSchemaVersion)
    {
    }

    /// <summary>
    /// An audit event with an explicit actor kind (D-028). An employee actor needs <paramref name="actorEmployeeId"/>;
    /// a worker or machine client needs <paramref name="actorSubjectId"/> and has no employee.
    /// </summary>
    public SharedAuditEvent(
        Guid id,
        DateTimeOffset occurredAt,
        Guid correlationId,
        string actorKind,
        Guid? actorEmployeeId,
        Guid? actorSubjectId,
        string moduleCode,
        string actionCode,
        string resourceType,
        Guid? resourceId,
        string outcome,
        string? beforeSnapshot,
        string? afterSnapshot,
        int? snapshotSchemaVersion)
    {
        if (!SharedAuditActorKinds.All.Contains(actorKind))
        {
            throw new ArgumentException("The audit actor kind is invalid.", nameof(actorKind));
        }

        if (actorKind == SharedAuditActorKinds.Employee)
        {
            if (actorEmployeeId is null || actorEmployeeId == Guid.Empty || actorSubjectId is not null)
            {
                throw new ArgumentException("An audit actor is required.", nameof(actorEmployeeId));
            }
        }
        else if (actorEmployeeId is not null || actorSubjectId is null || actorSubjectId == Guid.Empty)
        {
            throw new ArgumentException("A worker or machine-client actor needs a subject id and no employee.", nameof(actorSubjectId));
        }

        if (correlationId == Guid.Empty)
        {
            throw new ArgumentException("A correlation identifier is required.", nameof(correlationId));
        }

        Id = id == Guid.Empty ? throw new ArgumentException("An audit event id is required.", nameof(id)) : id;
        OccurredAt = occurredAt;
        CorrelationId = correlationId;
        ActorKind = actorKind;
        ActorEmployeeId = actorEmployeeId;
        ActorSubjectId = actorSubjectId;
        ModuleCode = RequireNonBlank(moduleCode, nameof(moduleCode));
        ActionCode = RequireNonBlank(actionCode, nameof(actionCode));
        ResourceType = RequireNonBlank(resourceType, nameof(resourceType));
        ResourceId = resourceId;
        Outcome = RequireOutcome(outcome);
        BeforeSnapshot = beforeSnapshot;
        AfterSnapshot = afterSnapshot;
        SnapshotSchemaVersion = snapshotSchemaVersion;
    }

    public Guid Id { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public Guid CorrelationId { get; private set; }
    public string ActorKind { get; private set; } = SharedAuditActorKinds.Employee;
    public Guid? ActorEmployeeId { get; private set; }
    public Guid? ActorSubjectId { get; private set; }
    public string ModuleCode { get; private set; } = string.Empty;
    public string ActionCode { get; private set; } = string.Empty;
    public string ResourceType { get; private set; } = string.Empty;
    public Guid? ResourceId { get; private set; }
    public string Outcome { get; private set; } = string.Empty;
    public string? BeforeSnapshot { get; private set; }
    public string? AfterSnapshot { get; private set; }
    public int? SnapshotSchemaVersion { get; private set; }

    private static string RequireNonBlank(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A non-blank value is required.", parameterName);
        }

        return value;
    }

    private static string RequireOutcome(string outcome) =>
        outcome is SharedAuditOutcomes.Succeeded or SharedAuditOutcomes.Denied
            ? outcome
            : throw new ArgumentException("Outcome must be Succeeded or Denied.", nameof(outcome));
}
