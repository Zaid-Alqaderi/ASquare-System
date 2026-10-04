using A.Square.InternalSystem.VendorDirectory.Application;

namespace A.Square.InternalSystem.VendorDirectory.UnitTests;

public sealed class VendorDirectoryFieldNormalizationTests
{
    [Theory]
    [InlineData("  vendor  ", "vendor")]
    [InlineData("\tvendor\r\n", "vendor")]
    [InlineData("ven dor", "ven dor")]
    [InlineData("\u00A0vendor\u00A0", "\u00A0vendor\u00A0")]
    public void Canonical_trim_uses_only_four_edge_characters(string raw, string expected) =>
        Assert.Equal(expected, VendorDirectoryFieldNormalization.TrimCanonicalEdges(raw));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    public void Optional_free_text_normalizes_blank_to_null(string? raw)
    {
        Assert.True(VendorDirectoryFieldNormalization.TryNormalizeOptionalFreeText(
            raw, 10, "field", out var normalized, out var error));
        Assert.Null(normalized);
        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    [InlineData("\u00A0")]
    public void Required_free_text_rejects_empty_or_whitespace_only(string? raw)
    {
        Assert.False(VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
            raw, 10, "field", out _, out var error));
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("hello\u0000world")]
    [InlineData("hello\u001Fworld")]
    [InlineData("hello\u007Fworld")]
    public void Free_text_rejects_control_characters(string raw)
    {
        Assert.False(VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
            raw, 100, "field", out _, out var error));
        Assert.Contains("control", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Length_limits_count_Unicode_scalars()
    {
        Assert.True(VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
            "😀😀", 2, "field", out var normalized, out _));
        Assert.Equal("😀😀", normalized);
        Assert.False(VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
            "😀😀😀", 2, "field", out _, out var error));
        Assert.Contains("2", error);
    }

    [Theory]
    [InlineData(" Alice.Bob+tag@Example.COM ", true, "alice.bob+tag@example.com")]
    [InlineData("a@b.co", true, "a@b.co")]
    [InlineData("a@b", false, null)]
    [InlineData(".a@example.com", false, null)]
    [InlineData("a..b@example.com", false, null)]
    [InlineData("a@@example.com", false, null)]
    [InlineData("álîce@example.com", false, null)]
    public void Email_validation_enforces_ascii_dot_atom_and_dns_domain(
        string raw,
        bool expected,
        string? expectedNormalized)
    {
        var success = VendorDirectoryFieldNormalization.TryNormalizeOptionalEmail(
            raw, out var normalized, out var error);

        Assert.Equal(expected, success);
        Assert.Equal(expectedNormalized, normalized);
        Assert.Equal(expected ? null : Assert.IsType<string>(error), error);
    }

    [Fact]
    public void Email_enforces_local_and_total_length_limits()
    {
        Assert.False(VendorDirectoryFieldNormalization.TryNormalizeOptionalEmail(
            $"{new string('a', 65)}@example.com", out _, out var localError));
        Assert.Contains("64", localError);

        var domain = string.Join('.', Enumerable.Repeat(new string('a', 60), 6));
        Assert.False(VendorDirectoryFieldNormalization.TryNormalizeOptionalEmail(
            $"a@{domain}.com", out _, out var totalError));
        Assert.Contains("320", totalError);
    }

    [Theory]
    [InlineData("https://example.com/path", true)]
    [InlineData("HTTPS://example.com/path", true)]
    [InlineData("http://example.com", false)]
    [InlineData("example.com", false)]
    [InlineData("https://", false)]
    [InlineData("https://user:pass@example.com", false)]
    [InlineData("https://example.com/a path", false)]
    public void Url_must_be_absolute_https_with_host_and_without_userinfo(string raw, bool expected)
    {
        var success = VendorDirectoryFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(
            raw, out var canonical, out var error);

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

    [Theory]
    [InlineData(1, 50, true, 0)]
    [InlineData(2, 100, true, 100)]
    [InlineData(0, 50, false, 0)]
    [InlineData(1, 0, false, 0)]
    [InlineData(1, 101, false, 0)]
    [InlineData(2147483647, 100, false, 0)]
    public void Pagination_skip_offset_enforces_bounds(int page, int pageSize, bool expected, int offset)
    {
        var success = VendorDirectoryFieldNormalization.TryGetSkipOffset(
            page, pageSize, out var actualOffset, out var error);

        Assert.Equal(expected, success);
        Assert.Equal(offset, actualOffset);
        Assert.Equal(expected, error.Length == 0);
    }
}
