namespace A.Square.InternalSystem.Identity.Domain.Authorization;

public sealed class EmployeeRole
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid RoleId { get; set; }
    public Guid? AssignedByEmployeeId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
