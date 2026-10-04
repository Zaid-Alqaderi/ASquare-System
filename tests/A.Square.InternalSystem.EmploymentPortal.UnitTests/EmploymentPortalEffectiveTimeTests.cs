using A.Square.InternalSystem.EmploymentPortal.Application;

namespace A.Square.InternalSystem.EmploymentPortal.UnitTests;

public sealed class EmploymentPortalEffectiveTimeTests
{
    [Fact]
    public void Resolve_uses_operation_now_when_all_starts_are_earlier_or_equal()
    {
        var now = DateTimeOffset.Parse("2026-09-22T12:00:00Z");
        var earlier = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

        Assert.Equal(now, EmploymentPortalEffectiveTime.Resolve(now, earlier, now));
    }

    [Fact]
    public void Resolve_advances_to_latest_future_effective_start()
    {
        var now = DateTimeOffset.Parse("2026-09-22T12:00:00Z");
        var futureA = DateTimeOffset.Parse("2026-10-01T00:00:00Z");
        var futureB = DateTimeOffset.Parse("2026-10-15T00:00:00Z");

        Assert.Equal(futureB, EmploymentPortalEffectiveTime.Resolve(now, futureA, futureB));
    }

    [Fact]
    public void Resolve_with_no_facets_returns_operation_now()
    {
        var now = DateTimeOffset.Parse("2026-09-22T12:00:00Z");
        Assert.Equal(now, EmploymentPortalEffectiveTime.Resolve(now, Array.Empty<DateTimeOffset>()));
    }

    [Fact]
    public void ClampEnd_never_precedes_started_at()
    {
        var started = DateTimeOffset.Parse("2026-10-01T00:00:00Z");
        var now = DateTimeOffset.Parse("2026-09-22T12:00:00Z");

        Assert.Equal(started, EmploymentPortalEffectiveTime.ClampEnd(now, started));
        Assert.Equal(started, EmploymentPortalEffectiveTime.ClampEnd(started, started));
        Assert.Equal(
            DateTimeOffset.Parse("2026-10-02T00:00:00Z"),
            EmploymentPortalEffectiveTime.ClampEnd(DateTimeOffset.Parse("2026-10-02T00:00:00Z"), started));
    }
}
