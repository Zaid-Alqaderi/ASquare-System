using System.Text;
using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class PdfIntakeEnvelopeValidatorTests
{
    [Theory]
    [InlineData("1.0")]
    [InlineData("1.1")]
    [InlineData("1.2")]
    [InlineData("1.3")]
    [InlineData("1.4")]
    [InlineData("1.5")]
    [InlineData("1.6")]
    [InlineData("1.7")]
    [InlineData("2.0")]
    public async Task Accepted_header_versions_with_lf_pass(string version)
    {
        var path = SubmissionTestSupport.WriteTempFile(
            Encoding.ASCII.GetBytes($"%PDF-{version}\n%\xE2\xE3\xCF\xD3\n%%EOF\n"),
            ".pdf");
        try
        {
            await PdfIntakeEnvelopeValidator.ValidateAsync(path, CancellationToken.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Accepted_header_with_crlf_passes()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            Encoding.ASCII.GetBytes("%PDF-1.4\r\n%%EOF\r\n"),
            ".pdf");
        try
        {
            await PdfIntakeEnvelopeValidator.ValidateAsync(path, CancellationToken.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Bom_prefixed_header_is_rejected()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF\n"))
            .ToArray();
        await AssertRejected(bytes);
    }

    [Fact]
    public async Task Bare_cr_header_line_ending_is_rejected()
    {
        await AssertRejected(Encoding.ASCII.GetBytes("%PDF-1.4\r%%EOF\n"));
    }

    [Fact]
    public async Task Missing_header_is_rejected()
    {
        await AssertRejected(Encoding.ASCII.GetBytes("not-a-pdf\n%%EOF\n"));
    }

    [Fact]
    public async Task Unsupported_version_is_rejected()
    {
        await AssertRejected(Encoding.ASCII.GetBytes("%PDF-2.1\n%%EOF\n"));
    }

    [Fact]
    public async Task Missing_terminal_eof_is_rejected()
    {
        await AssertRejected(Encoding.ASCII.GetBytes("%PDF-1.4\ntrailer\n"));
    }

    [Fact]
    public async Task Non_whitespace_after_eof_is_rejected()
    {
        await AssertRejected(Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF\nextra"));
    }

    [Fact]
    public async Task Permitted_trailing_whitespace_after_eof_is_accepted()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            "%PDF-1.4\n%%EOF\0\t\n\f\r "u8.ToArray(),
            ".pdf");
        try
        {
            await PdfIntakeEnvelopeValidator.ValidateAsync(path, CancellationToken.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Tail_window_is_bounded_to_64_kib()
    {
        var builder = new List<byte>();
        builder.AddRange(Encoding.ASCII.GetBytes("%PDF-1.4\n"));
        builder.AddRange(Enumerable.Repeat((byte)'A', PdfIntakeEnvelopeValidator.MaxTailBytes + 8));
        builder.AddRange(Encoding.ASCII.GetBytes("%%EOF\n"));
        // EOF is within the last 64 KiB → still accepted (no deep parse).
        var path = SubmissionTestSupport.WriteTempFile(builder.ToArray(), ".pdf");
        try
        {
            await PdfIntakeEnvelopeValidator.ValidateAsync(path, CancellationToken.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Eof_outside_tail_window_is_rejected()
    {
        var builder = new List<byte>();
        builder.AddRange(Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF\n"));
        builder.AddRange(Enumerable.Repeat((byte)'B', PdfIntakeEnvelopeValidator.MaxTailBytes + 4));
        await AssertRejected(builder.ToArray());
    }

    [Fact]
    public async Task Encrypted_envelope_valid_pdf_passes_intake_without_safety_claim()
    {
        // D-19: encryption determination is deferred; intake only checks envelope.
        var path = SubmissionTestSupport.WriteTempFile(SubmissionTestSupport.EncryptedPdfBytes(), ".pdf");
        try
        {
            await PdfIntakeEnvelopeValidator.ValidateAsync(path, CancellationToken.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Cancellation_is_honored()
    {
        var path = SubmissionTestSupport.WriteTempFile(SubmissionTestSupport.MinimalPdfBytes(), ".pdf");
        try
        {
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => PdfIntakeEnvelopeValidator.ValidateAsync(path, cts.Token));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Incremental_hash_matches_full_file_digest()
    {
        var bytes = SubmissionTestSupport.MinimalPdfBytes();
        var path = SubmissionTestSupport.WriteTempFile(bytes, ".pdf");
        try
        {
            var hex = await UploadedFileInspector.HashFileAsync(path, CancellationToken.None);
            var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
            Assert.Equal(expected, hex);
            Assert.Equal(64, hex.Length);
            Assert.Matches("^[0-9a-f]{64}$", hex);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task AssertRejected(byte[] content)
    {
        var path = SubmissionTestSupport.WriteTempFile(content, ".pdf");
        try
        {
            var exception = await Assert.ThrowsAsync<SubmissionException>(
                () => PdfIntakeEnvelopeValidator.ValidateAsync(path, CancellationToken.None));
            Assert.Equal(SubmissionFailureKind.FileType, exception.Kind);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
