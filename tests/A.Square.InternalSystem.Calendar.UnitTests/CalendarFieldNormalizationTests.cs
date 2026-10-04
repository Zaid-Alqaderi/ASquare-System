using System.Text;
using A.Square.InternalSystem.Calendar.Application;

namespace A.Square.InternalSystem.Calendar.UnitTests;

public sealed class CalendarFieldNormalizationTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("\t\n\r", null)]
    [InlineData("  hello  ", "hello")]
    [InlineData("\thello\n", "hello")]
    public void CanonicalTrimToNull_uses_only_the_four_canonical_edge_characters(string? input, string? expected) =>
        Assert.Equal(expected, CalendarFieldNormalization.CanonicalTrimToNull(input));

    [Fact]
    public void CanonicalTrimToNull_preserves_interior_whitespace_and_nbsp()
    {
        const char nbsp = '\u00A0';
        Assert.Equal($"hello{nbsp}world", CalendarFieldNormalization.CanonicalTrimToNull($"  hello{nbsp}world  "));
        Assert.Equal($"{nbsp}hello{nbsp}", CalendarFieldNormalization.CanonicalTrimToNull($"{nbsp}hello{nbsp}"));
    }

    [Theory]
    [InlineData("https://meet.example.com/room", true)]
    [InlineData("HTTPS://meet.example.com/room", true)]
    [InlineData("https://meet.example.com/room?x=1", true)]
    [InlineData("http://meet.example.com/room", false)]
    [InlineData("ftp://meet.example.com/room", false)]
    [InlineData("meet.example.com/room", false)]
    [InlineData("https://user:pass@meet.example.com/room", false)]
    [InlineData("https://", false)]
    public void TryCanonicalizeHttpsAbsoluteUri_accepts_https_and_rejects_non_https(string url, bool expected)
    {
        var success = CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(url, out var canonical, out var error);
        Assert.Equal(expected, success);
        if (expected)
        {
            Assert.NotNull(canonical);
            Assert.StartsWith("https://", canonical, StringComparison.OrdinalIgnoreCase);
            Assert.Null(error);
        }
        else
        {
            Assert.Null(canonical);
            Assert.NotNull(error);
        }
    }

    [Fact]
    public void TryCanonicalizeHttpsAbsoluteUri_rejects_whitespace_and_controls_and_null_clears()
    {
        Assert.True(CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(null, out var cleared, out var clearError));
        Assert.Null(cleared);
        Assert.Null(clearError);

        Assert.True(CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri("  ", out cleared, out clearError));
        Assert.Null(cleared);
        Assert.Null(clearError);

        Assert.False(CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(
            "https://meet.example.com/room path",
            out _,
            out var whitespaceError));
        Assert.Contains("whitespace", whitespaceError, StringComparison.OrdinalIgnoreCase);

        Assert.False(CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(
            "https://meet.example.com/\u0001",
            out _,
            out var controlError));
        Assert.Contains("control", controlError, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("alice@example.com", true, "alice@example.com")]
    [InlineData("  Alice.Bob+tag@Example.COM  ", true, "alice.bob+tag@example.com")]
    [InlineData("a@b.co", true, "a@b.co")]
    [InlineData("not-an-email", false, null)]
    [InlineData("a@b", false, null)]
    [InlineData("@example.com", false, null)]
    [InlineData("alice@", false, null)]
    [InlineData("alice@@example.com", false, null)]
    [InlineData("alice@exa mple.com", false, null)]
    [InlineData("alice@exámple.com", false, null)]
    public void TryNormalizeExternalEmail_enforces_ascii_dot_atom_grammar(
        string? raw,
        bool expected,
        string? expectedNormalized)
    {
        var success = CalendarFieldNormalization.TryNormalizeExternalEmail(raw, out var normalized, out var error);
        Assert.Equal(expected, success);
        Assert.Equal(expectedNormalized, normalized);
        if (expected)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.NotNull(error);
        }
    }

    [Fact]
    public void TryNormalizeExternalEmail_null_or_blank_is_optional_clear()
    {
        Assert.True(CalendarFieldNormalization.TryNormalizeExternalEmail(null, out var normalized, out var error));
        Assert.Null(normalized);
        Assert.Null(error);

        Assert.True(CalendarFieldNormalization.TryNormalizeExternalEmail(" \t ", out normalized, out error));
        Assert.Null(normalized);
        Assert.Null(error);
    }

    [Fact]
    public void TryNormalizeIanaTimeZoneId_accepts_Etc_UTC_and_rejects_bare_UTC()
    {
        Assert.True(CalendarFieldNormalization.TryNormalizeIanaTimeZoneId("Etc/UTC", out var normalized, out var error));
        Assert.Equal("Etc/UTC", normalized);
        Assert.Null(error);

        Assert.False(CalendarFieldNormalization.TryNormalizeIanaTimeZoneId("UTC", out _, out var bareError));
        Assert.Contains("Etc/UTC", bareError, StringComparison.Ordinal);

        Assert.True(CalendarFieldNormalization.TryNormalizeIanaTimeZoneId("Asia/Riyadh", out normalized, out error));
        Assert.Equal("Asia/Riyadh", normalized);
        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Not/AZone")]
    [InlineData("Eastern Standard Time")]
    public void TryNormalizeIanaTimeZoneId_rejects_missing_and_non_iana(string? raw)
    {
        Assert.False(CalendarFieldNormalization.TryNormalizeIanaTimeZoneId(raw, out _, out var error));
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("2026-09-09T12:00:00Z", true)]
    [InlineData("2026-09-09T12:00:00.1234567Z", true)]
    [InlineData("2026-09-09T15:00:00+03:00", true)]
    [InlineData("2026-09-09T12:00:00", false)]
    [InlineData("2026-09-09", false)]
    [InlineData("not-a-timestamp", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TryParseRfc3339UtcInstant_requires_Z_or_explicit_offset(string? raw, bool expected)
    {
        var success = CalendarFieldNormalization.TryParseRfc3339UtcInstant(raw, "startsAt", out var instant, out var error);
        Assert.Equal(expected, success);
        if (expected)
        {
            Assert.Equal(TimeSpan.Zero, instant.Offset);
            Assert.Null(error);
        }
        else
        {
            Assert.NotNull(error);
        }
    }

    [Fact]
    public void TryParseRfc3339UtcInstant_preserves_Z_as_exact_utc_instant()
    {
        Assert.True(CalendarFieldNormalization.TryParseRfc3339UtcInstant(
            "2026-10-15T09:00:00Z",
            "startsAt",
            out var instant,
            out _));
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 9, 0, 0, TimeSpan.Zero), instant);
        Assert.Equal(TimeSpan.Zero, instant.Offset);
    }

    [Fact]
    public void TryParseRfc3339UtcInstant_normalizes_positive_offset_to_utc()
    {
        Assert.True(CalendarFieldNormalization.TryParseRfc3339UtcInstant(
            "2026-10-15T09:00:00+03:00",
            "startsAt",
            out var instant,
            out _));
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 6, 0, 0, TimeSpan.Zero), instant);
    }

    [Fact]
    public void TryParseRfc3339UtcInstant_normalizes_negative_offset_to_utc()
    {
        Assert.True(CalendarFieldNormalization.TryParseRfc3339UtcInstant(
            "2026-10-15T09:00:00-05:00",
            "startsAt",
            out var instant,
            out _));
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 14, 0, 0, TimeSpan.Zero), instant);
    }

    [Fact]
    public void TryParseRfc3339UtcInstant_results_are_independent_of_host_local_offset()
    {
        // Regression guard for Hosts whose local offset is not UTC (e.g. UTC+03).
        // Quoted-'Z' ParseExact previously reinterpreted 09:00Z as local 09:00 → shifted UTC.
        var localOffset = TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc));
        var buggyLocalReinterpretation = new DateTimeOffset(2026, 10, 15, 9, 0, 0, localOffset).ToUniversalTime();

        Assert.True(CalendarFieldNormalization.TryParseRfc3339UtcInstant(
            "2026-10-15T09:00:00Z",
            "startsAt",
            out var zInstant,
            out _));
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 9, 0, 0, TimeSpan.Zero), zInstant);

        Assert.True(CalendarFieldNormalization.TryParseRfc3339UtcInstant(
            "2026-10-15T09:00:00+03:00",
            "startsAt",
            out var plusThree,
            out _));
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 6, 0, 0, TimeSpan.Zero), plusThree);

        if (localOffset != TimeSpan.Zero)
        {
            Assert.NotEqual(buggyLocalReinterpretation, zInstant);
        }

        Assert.Equal(9, zInstant.UtcDateTime.Hour);
    }

    [Fact]
    public void TryParseRfc3339UtcInstant_normalizes_offset_to_utc()
    {
        Assert.True(CalendarFieldNormalization.TryParseRfc3339UtcInstant(
            "2026-09-09T15:00:00+03:00",
            "startsAt",
            out var instant,
            out _));
        Assert.Equal(new DateTimeOffset(2026, 9, 9, 12, 0, 0, TimeSpan.Zero), instant);
    }

    [Fact]
    public void HasMeaningfulContent_rejects_whitespace_only_including_nbsp()
    {
        Assert.True(CalendarFieldNormalization.HasMeaningfulContent("a"));
        Assert.False(CalendarFieldNormalization.HasMeaningfulContent(" \t\n\r"));
        Assert.False(CalendarFieldNormalization.HasMeaningfulContent("\u00A0\u00A0"));
        Assert.True(CalendarFieldNormalization.HasMeaningfulContent("a\u00A0b"));
    }

    [Fact]
    public void TryNormalizeRequiredFreeText_trims_enforces_meaningful_content_and_scalar_cap()
    {
        Assert.True(CalendarFieldNormalization.TryNormalizeRequiredFreeText(
            "  Title  ",
            10,
            "title",
            out var normalized,
            out var error));
        Assert.Equal("Title", normalized);
        Assert.Null(error);

        Assert.False(CalendarFieldNormalization.TryNormalizeRequiredFreeText(
            " \t ",
            10,
            "title",
            out _,
            out error));
        Assert.Contains("meaningful", error, StringComparison.OrdinalIgnoreCase);

        Assert.False(CalendarFieldNormalization.TryNormalizeRequiredFreeText(
            new string('a', 11),
            10,
            "title",
            out _,
            out error));
        Assert.Contains("10", error);
    }

    [Fact]
    public void UnicodeScalarCount_counts_emoji_as_one_scalar()
    {
        Assert.Equal(1, CalendarFieldNormalization.UnicodeScalarCount("😀"));
        Assert.Equal(2000, CalendarFieldNormalization.UnicodeScalarCount(new string(Enumerable.Repeat("😀", 2000).SelectMany(v => v).ToArray())));
    }

    [Fact]
    public void EscapeIlikePattern_escapes_backslash_percent_and_underscore()
    {
        Assert.Equal(@"a\\b\%c\_d", CalendarFieldNormalization.EscapeIlikePattern(@"a\b%c_d"));
        Assert.Equal("plain", CalendarFieldNormalization.EscapeIlikePattern("plain"));
    }
}
