namespace A.Square.InternalSystem.Domain.Abstractions;

/// <summary>
/// Single source of truth for the seeded A Square department identifiers
/// (see PHYSICAL_DATA_MODEL.md, foundation seed data). These values are persisted by
/// published migrations and must never change.
/// </summary>
public static class WellKnownDepartmentIds
{
    /// <summary>Department code <c>IT_SOLUTIONS</c>.</summary>
    public static readonly Guid ItSolutions = new("10000000-0000-0000-0000-000000000001");

    /// <summary>Department code <c>MARKETING</c>.</summary>
    public static readonly Guid Marketing = new("10000000-0000-0000-0000-000000000002");

    /// <summary>Department code <c>EVENTS</c>.</summary>
    public static readonly Guid Events = new("10000000-0000-0000-0000-000000000003");
}
