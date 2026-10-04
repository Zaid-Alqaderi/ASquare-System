using A.Square.InternalSystem.Calendar.Application;

namespace A.Square.InternalSystem.Calendar.UnitTests;

public sealed class CalendarListQueryConstraintsTests
{
    [Fact]
    public void Skip_offset_accepts_largest_safe_int_offset()
    {
        Assert.True(CalendarListQueryConstraints.TryGetSkipOffset(int.MaxValue, 1, out var offset, out var error));
        Assert.Equal(int.MaxValue - 1, offset);
        Assert.Equal(string.Empty, error);

        Assert.True(CalendarListQueryConstraints.TryGetSkipOffset(1_073_741_824, 2, out var pageSizeTwoOffset, out var pageSizeTwoError));
        Assert.Equal(2_147_483_646, pageSizeTwoOffset);
        Assert.Equal(string.Empty, pageSizeTwoError);
    }

    [Fact]
    public void Skip_offset_rejects_first_overflowing_combination_and_large_page_size()
    {
        Assert.False(CalendarListQueryConstraints.TryGetSkipOffset(int.MaxValue, 2, out _, out var overflowPageSize));
        Assert.Contains("offset", overflowPageSize, StringComparison.OrdinalIgnoreCase);

        Assert.False(CalendarListQueryConstraints.TryGetSkipOffset(1_073_741_825, 2, out _, out var firstOverflow));
        Assert.Contains("offset", firstOverflow, StringComparison.OrdinalIgnoreCase);

        Assert.False(CalendarListQueryConstraints.TryGetSkipOffset(int.MaxValue, 100, out _, out var largePageSize));
        Assert.Contains("offset", largePageSize, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Exclusive_to_rejects_date_max_and_accepts_the_prior_day()
    {
        Assert.False(CalendarListQueryConstraints.TryGetExclusiveUpperBound(DateOnly.MaxValue, out _, out var maxError));
        Assert.Contains("date", maxError, StringComparison.OrdinalIgnoreCase);

        var prior = DateOnly.MaxValue.AddDays(-1);
        Assert.True(CalendarListQueryConstraints.TryGetExclusiveUpperBound(prior, out var exclusive, out var error));
        Assert.Equal(DateOnly.MaxValue, exclusive);
        Assert.Equal(string.Empty, error);
    }

    [Theory]
    [InlineData(199)]
    [InlineData(200)]
    [InlineData(201)]
    public void Exclusive_to_accepts_199_200_and_201_day_inclusive_spans(int inclusiveDays)
    {
        var from = new DateOnly(2026, 1, 1);
        var to = from.AddDays(inclusiveDays - 1);
        Assert.True(CalendarListQueryConstraints.TryGetExclusiveUpperBound(to, out var exclusive, out var error));
        Assert.Equal(to.AddDays(1), exclusive);
        Assert.Equal(string.Empty, error);
        Assert.Equal(inclusiveDays, to.DayNumber - from.DayNumber + 1);
    }
}
