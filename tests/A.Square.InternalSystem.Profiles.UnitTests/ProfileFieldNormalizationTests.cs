using System.Text;
using A.Square.InternalSystem.Profiles.Application;

namespace A.Square.InternalSystem.Profiles.UnitTests;

public sealed class ProfileFieldNormalizationTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("\t\n\r", null)]
    [InlineData("  hello  ", "hello")]
    [InlineData("\thello\n", "hello")]
    public void CanonicalTrimToNull_uses_only_the_four_canonical_edge_characters(string? input, string? expected) =>
        Assert.Equal(expected, ProfileFieldNormalization.CanonicalTrimToNull(input));

    [Fact]
    public void CanonicalTrimToNull_preserves_interior_whitespace_and_nbsp()
    {
        const char nbsp = '\u00A0';
        Assert.Equal($"hello{nbsp}world", ProfileFieldNormalization.CanonicalTrimToNull($"  hello{nbsp}world  "));
        Assert.Equal($"{nbsp}hello{nbsp}", ProfileFieldNormalization.CanonicalTrimToNull($"{nbsp}hello{nbsp}"));
    }

    [Fact]
    public void TryNormalizeBiography_preserves_nbsp_and_rejects_over_2000_runes()
    {
        const char nbsp = '\u00A0';
        Assert.True(ProfileFieldNormalization.TryNormalizeBiography($"  bio{nbsp}text  ", out var normalized, out var error));
        Assert.Equal($"bio{nbsp}text", normalized);
        Assert.Null(error);

        var tooLong = new string('a', 2001);
        Assert.False(ProfileFieldNormalization.TryNormalizeBiography(tooLong, out _, out error));
        Assert.Contains("2000", error);

        var emoji = new string(Enumerable.Repeat("😀", 2000).SelectMany(value => value).ToArray());
        Assert.Equal(2000, ProfileFieldNormalization.UnicodeScalarCount(emoji));
        Assert.True(ProfileFieldNormalization.TryNormalizeBiography(emoji, out var emojiBio, out _));
        Assert.Equal(emoji, emojiBio);

        Assert.False(ProfileFieldNormalization.TryNormalizeBiography(emoji + "x", out _, out _));
    }

    [Fact]
    public void TryNormalizeBiography_empty_after_trim_becomes_null()
    {
        Assert.True(ProfileFieldNormalization.TryNormalizeBiography(" \t\n\r ", out var normalized, out var error));
        Assert.Null(normalized);
        Assert.Null(error);
    }

    [Theory]
    [InlineData("+1 (555) 123-4567", true)]
    [InlineData("5551234", true)]
    [InlineData("123456789012345", true)]
    [InlineData("123456", false)]
    [InlineData("1234567890123456", false)]
    [InlineData("555-1234ext", false)]
    [InlineData("++15551234", false)]
    [InlineData("1555+1234", false)]
    public void TryNormalizeWorkPhone_enforces_ascii_digit_count_and_format(string phone, bool expected)
    {
        var success = ProfileFieldNormalization.TryNormalizeWorkPhone(phone, out var normalized, out var error);
        Assert.Equal(expected, success);
        if (expected)
        {
            Assert.Equal(phone, normalized);
            Assert.Null(error);
        }
        else
        {
            Assert.NotNull(error);
        }
    }

    [Fact]
    public void TryNormalizeWorkPhone_rejects_nbsp_and_non_ascii_digits()
    {
        Assert.False(ProfileFieldNormalization.TryNormalizeWorkPhone("555\u00A01234", out _, out var nbspError));
        Assert.Contains("invalid", nbspError, StringComparison.OrdinalIgnoreCase);

        // Arabic-Indic digit '١' (U+0661) is Char.IsDigit true but must be rejected.
        Assert.True(char.IsDigit('\u0661'));
        Assert.False(ProfileFieldNormalization.TryNormalizeWorkPhone("١٢٣٤٥٦٧", out _, out var digitError));
        Assert.Contains("invalid", digitError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryNormalizeWorkPhone_empty_after_trim_becomes_null()
    {
        Assert.True(ProfileFieldNormalization.TryNormalizeWorkPhone(" \t ", out var normalized, out var error));
        Assert.Null(normalized);
        Assert.Null(error);
    }

    [Fact]
    public void TryNormalizeWorkPhone_rejects_over_32_unicode_scalar_values_with_exact_message()
    {
        var tooLong = new string('1', 33);
        Assert.False(ProfileFieldNormalization.TryNormalizeWorkPhone(tooLong, out _, out var error));
        Assert.Equal("Work phone must not exceed 32 Unicode scalar values.", error);
    }

    [Fact]
    public void EscapeIlikePattern_escapes_backslash_percent_and_underscore()
    {
        Assert.Equal(@"a\\b\%c\_d", ProfileFieldNormalization.EscapeIlikePattern(@"a\b%c_d"));
        Assert.Equal("plain", ProfileFieldNormalization.EscapeIlikePattern("plain"));
    }
}
