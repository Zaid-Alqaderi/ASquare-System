using System.IO.Compression;
using System.Text;
using A.Square.InternalSystem.FilesRepository.Application;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

[Collection(FilesUploadTempTestCollection.Name)]
public sealed class FilesRepositoryContentValidatorTests
{
    [Fact]
    public async Task Rejects_disallowed_extension_and_empty_content()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var empty = new MemoryStream();
        var (emptyResult, emptyError, _) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "bad.exe",
            "application/octet-stream",
            null,
            empty,
            null,
            null,
            cancellationToken);
        Assert.Null(emptyResult);
        Assert.NotNull(emptyError);

        await using var payload = new MemoryStream("%PDF-1.4\n"u8.ToArray());
        var (pdfResult, _, _) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "notes.pdf",
            "application/pdf",
            payload.Length,
            payload,
            null,
            null,
            cancellationToken);
        Assert.NotNull(pdfResult);
        FilesRepositoryContentValidator.TryDeleteTemporaryUpload(pdfResult!.TemporaryFilePath);
    }

    [Fact]
    public async Task Rejects_extension_mime_mismatch_and_bad_magic_bytes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var pdfBytes = new MemoryStream("%PDF-1.4\n"u8.ToArray());
        var (mismatch, mismatchError, _) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "notes.pdf",
            "image/png",
            pdfBytes.Length,
            pdfBytes,
            null,
            null,
            cancellationToken);
        Assert.Null(mismatch);
        Assert.Contains("content type", mismatchError, StringComparison.OrdinalIgnoreCase);

        await using var fakePdf = new MemoryStream("not-a-pdf"u8.ToArray());
        var (badMagic, magicError, _) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "notes.pdf",
            "application/pdf",
            fakePdf.Length,
            fakePdf,
            null,
            null,
            cancellationToken);
        Assert.Null(badMagic);
        Assert.Contains("declared type", magicError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Rejects_path_like_and_control_filenames()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var payload = new MemoryStream("%PDF-1.4\n"u8.ToArray());
        foreach (var name in new[] { @"..\escape.pdf", "folder/file.pdf", "bad\0.pdf", ".", ".." })
        {
            payload.Position = 0;
            var (result, error, _) = await FilesRepositoryContentValidator.ValidateUploadAsync(
                name,
                "application/pdf",
                payload.Length,
                payload,
                null,
                null,
                cancellationToken);
            Assert.Null(result);
            Assert.Contains("file name", error, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Rejects_malformed_and_cross_family_ooxml_packages()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var zipOnly = new MemoryStream(BuildZip(("readme.txt", "hello"u8.ToArray())));
        var (missingTypes, _, _) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "doc.docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            zipOnly.Length,
            zipOnly,
            null,
            null,
            cancellationToken);
        Assert.Null(missingTypes);

        await using var crossFamily = new MemoryStream(BuildZip(
            ("[Content_Types].xml", "<Types/>"u8.ToArray()),
            ("xl/workbook.xml", "<workbook/>"u8.ToArray())));
        var (cross, _, _) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "doc.docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            crossFamily.Length,
            crossFamily,
            null,
            null,
            cancellationToken);
        Assert.Null(cross);

        await using var validDocx = new MemoryStream(BuildZip(
            ("[Content_Types].xml", "<Types/>"u8.ToArray()),
            ("word/document.xml", "<w:document/>"u8.ToArray())));
        var (ok, _, _) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "doc.docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            validDocx.Length,
            validDocx,
            null,
            null,
            cancellationToken);
        Assert.NotNull(ok);
        FilesRepositoryContentValidator.TryDeleteTemporaryUpload(ok!.TemporaryFilePath);
    }

    [Fact]
    public async Task Exact_size_ceiling_uses_declared_size_without_allocating_100_mib()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var max = FilesRepositoryUploadPolicy.MaxFileSizeBytes;

        await using var unused = new MemoryStream("%PDF-1.4\n"u8.ToArray());
        var (_, overError, overLarge) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "big.pdf",
            "application/pdf",
            max + 1,
            unused,
            null,
            null,
            cancellationToken);
        Assert.True(overLarge);
        Assert.Contains("100 MiB", overError, StringComparison.Ordinal);

        await using var tiny = new MemoryStream("%PDF-1.4\n"u8.ToArray());
        var (_, mismatchError, exactDeclaredLarge) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "exact.pdf",
            "application/pdf",
            max,
            tiny,
            null,
            null,
            cancellationToken);
        Assert.False(exactDeclaredLarge);
        Assert.Contains("declared file size", mismatchError, StringComparison.OrdinalIgnoreCase);

        await using var overflow = new SyntheticByteStream(max + 1, "%PDF-1.4\n"u8.ToArray());
        var (_, _, streamedLarge) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            "stream.pdf",
            "application/pdf",
            null,
            overflow,
            null,
            null,
            cancellationToken);
        Assert.True(streamedLarge);
        Assert.True(overflow.BytesRead <= max + 81_920);
    }

    [Fact]
    public void Canonical_trim_rejects_empty_display_name_updates()
    {
        var ok = FilesRepositoryContentValidator.TryNormalizeMetadataUpdate(
            "  ",
            null,
            out _,
            out _,
            out var error);
        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void Allowlist_covers_ratified_extensions_only()
    {
        Assert.Equal(10, FilesRepositoryUploadPolicy.ExtensionContentTypes.Count);
        Assert.False(FilesRepositoryUploadPolicy.ExtensionContentTypes.ContainsKey(".exe"));
        Assert.False(FilesRepositoryUploadPolicy.ExtensionContentTypes.ContainsKey(".zip"));
        Assert.Equal("application/pdf", FilesRepositoryUploadPolicy.ExtensionContentTypes[".pdf"]);
    }

    private static byte[] BuildZip(params (string Name, byte[] Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var entryStream = entry.Open();
                entryStream.Write(content);
            }
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Yields <paramref name="length"/> bytes without allocating a backing array of that size.
    /// </summary>
    private sealed class SyntheticByteStream(long length, byte[] prefix) : Stream
    {
        private long _position;

        public long BytesRead { get; private set; }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => length;
        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_position >= length)
            {
                return 0;
            }

            var remaining = (int)Math.Min(count, length - _position);
            for (var index = 0; index < remaining; index++)
            {
                buffer[offset + index] = _position + index < prefix.Length
                    ? prefix[_position + index]
                    : (byte)'0';
            }

            _position += remaining;
            BytesRead += remaining;
            return remaining;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
