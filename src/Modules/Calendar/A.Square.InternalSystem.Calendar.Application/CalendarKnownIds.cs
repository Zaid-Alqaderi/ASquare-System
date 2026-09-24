using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Calendar.Application;

/// <summary>
/// Calendar-local copies of foundation seed identifiers so Calendar.Application
/// does not reference Organization.Domain.
/// </summary>
public static class CalendarKnownIds
{
    /// <summary>
    /// Events department seed UUID (matches foundation <c>10000000-0000-0000-0000-000000000003</c>).
    /// </summary>
    public static readonly Guid EventsDepartmentId = WellKnownDepartmentIds.Events;
}
