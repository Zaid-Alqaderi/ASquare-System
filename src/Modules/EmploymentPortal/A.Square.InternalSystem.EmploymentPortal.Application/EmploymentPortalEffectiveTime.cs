namespace A.Square.InternalSystem.EmploymentPortal.Application;

/// <summary>
/// Resolves the chronology instant used when ending or replacing active dated workforce facets.
/// Audit/occurrence timestamps remain the separate wall-clock operation time.
/// </summary>
/// <remarks>
/// Canonical bootstrap (D-011) may leave active facets future-effective
/// (<c>started_at &gt; operationNow</c>). Ending those facets at <c>operationNow</c> would violate
/// <c>ended_at &gt;= started_at</c>. The mutation effective instant is therefore
/// <c>Max(operationNow, max(started_at of facets being ended))</c>. Replacement facets start at
/// that same instant so chronology stays continuous without weakening database CHECKs.
/// </remarks>
public static class EmploymentPortalEffectiveTime
{
    public static DateTimeOffset Resolve(
        DateTimeOffset operationNow,
        IEnumerable<DateTimeOffset> startedAtsBeingEnded)
    {
        ArgumentNullException.ThrowIfNull(startedAtsBeingEnded);

        var effectiveAt = operationNow;
        foreach (var startedAt in startedAtsBeingEnded)
        {
            if (startedAt > effectiveAt)
            {
                effectiveAt = startedAt;
            }
        }

        return effectiveAt;
    }

    public static DateTimeOffset Resolve(
        DateTimeOffset operationNow,
        params DateTimeOffset[] startedAtsBeingEnded) =>
        Resolve(operationNow, (IEnumerable<DateTimeOffset>)startedAtsBeingEnded);

    /// <summary>
    /// Ensures a facet end instant never precedes its own <paramref name="startedAt"/>.
    /// </summary>
    public static DateTimeOffset ClampEnd(DateTimeOffset proposedEndAt, DateTimeOffset startedAt) =>
        proposedEndAt >= startedAt ? proposedEndAt : startedAt;
}
