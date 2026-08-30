using System.IO.Compression;
using System.Net.Http.Headers;
using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class UploadedFileInspectorTests
{
    [Fact]
    public async Task Encrypted_envelope_valid_pdf_passes_inspection_for_pending_scan()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            SubmissionTestSupport.EncryptedPdfBytes(),
            ".pdf");
        try
        {
            var inspected = await UploadedFileInspector.InspectCareerCvAsync(
                path,
                "resume.pdf",
                "application/pdf",
                CancellationToken.None);
            Assert.Equal("application/pdf", inspected.DetectedContentType);
            Assert.Equal(".pdf", inspected.NormalizedExtension);
            Assert.False(string.IsNullOrWhiteSpace(inspected.Sha256Hex));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Minimal_pdf_passes_service_attachment_inspection()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            SubmissionTestSupport.MinimalPdfBytes(),
            ".pdf");
        try
        {
            var inspected = await UploadedFileInspector.InspectServiceAttachmentAsync(
                path,
                "brief.pdf",
                "application/pdf",
                CancellationToken.None);
            Assert.Equal("application/pdf", inspected.DetectedContentType);
            Assert.Equal(".pdf", inspected.NormalizedExtension);
        }
        finally
        {
            File.Delete(path);
        }
    }
    [Fact]
    public async Task Minimal_docx_passes_service_attachment_inspection()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            SubmissionTestSupport.MinimalDocxBytes(),
            ".docx");
        try
        {
            var inspected = await UploadedFileInspector.InspectServiceAttachmentAsync(
                path,
                "brief.docx",
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                CancellationToken.None);
            Assert.Equal(
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                inspected.DetectedContentType);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Renamed_zip_pdf_rejected()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            SubmissionTestSupport.MinimalDocxBytes(),
            ".pdf");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "renamed.pdf",
                    "application/pdf",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Mismatched_declared_content_type_rejected()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            SubmissionTestSupport.MinimalPdfBytes(),
            ".pdf");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "brief.pdf",
                    "image/png",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Minimal_png_passes_service_attachment_inspection()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            SubmissionTestSupport.MinimalPngBytes(),
            ".png");
        try
        {
            var inspected = await UploadedFileInspector.InspectServiceAttachmentAsync(
                path,
                "image.png",
                "image/png",
                CancellationToken.None);
            Assert.Equal("image/png", inspected.DetectedContentType);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Minimal_pptx_xlsx_and_jpeg_pass_service_inspection()
    {
        await AssertInspected(
            SubmissionTestSupport.MinimalPptxBytes(),
            ".pptx",
            "deck.pptx",
            "application/vnd.openxmlformats-officedocument.presentationml.presentation");
        await AssertInspected(
            SubmissionTestSupport.MinimalXlsxBytes(),
            ".xlsx",
            "sheet.xlsx",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        await AssertInspected(SubmissionTestSupport.MinimalJpegBytes(), ".jpeg", "photo.jpeg", "image/jpeg");
    }

    [Fact]
    public async Task Career_cv_rejects_png()
    {
        var path = SubmissionTestSupport.WriteTempFile(SubmissionTestSupport.MinimalPngBytes(), ".png");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectCareerCvAsync(
                    path,
                    "cv.png",
                    "image/png",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Traversal_filename_rejected()
    {
        var path = SubmissionTestSupport.WriteTempFile(SubmissionTestSupport.MinimalPdfBytes(), ".pdf");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "file..name.pdf",
                    "application/pdf",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Arbitrary_zip_without_ooxml_parts_is_rejected()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            archive.CreateEntry("readme.txt");
        }

        var path = SubmissionTestSupport.WriteTempFile(memory.ToArray(), ".docx");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "archive.docx",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Zip_traversal_entry_is_rejected()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            archive.CreateEntry("../evil.xml");
            archive.CreateEntry("[Content_Types].xml");
            archive.CreateEntry("_rels/.rels");
            archive.CreateEntry("word/document.xml");
        }

        var path = SubmissionTestSupport.WriteTempFile(memory.ToArray(), ".docx");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "traverse.docx",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Duplicate_zip_entries_are_rejected()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            archive.CreateEntry("[Content_Types].xml");
            archive.CreateEntry("_rels/.rels");
            archive.CreateEntry("word/document.xml");
            archive.CreateEntry("word/document.xml");
        }

        var path = SubmissionTestSupport.WriteTempFile(memory.ToArray(), ".docx");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "dup.docx",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Oversized_service_attachment_is_rejected()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            new byte[SubmissionLimits.MaxServiceAttachmentBytes + 1],
            ".pdf");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "huge.pdf",
                    "application/pdf",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Cancelled_inspection_throws()
    {
        var path = SubmissionTestSupport.WriteTempFile(SubmissionTestSupport.MinimalPdfBytes(), ".pdf");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try
        {
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "brief.pdf",
                    "application/pdf",
                    cancelled.Token));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Oversized_filename_is_rejected()
    {
        var path = SubmissionTestSupport.WriteTempFile(SubmissionTestSupport.MinimalPdfBytes(), ".pdf");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    new string('a', UploadedFileInspector.MaxFileNameLength) + ".pdf",
                    "application/pdf",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Macro_enabled_docx_rejected()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var types = archive.CreateEntry("[Content_Types].xml");
            using (var stream = types.Open())
            {
                var xml = """
                    <?xml version="1.0"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                    <Override PartName="/word/document.xml" ContentType="application/vnd.ms-word.document.macroEnabled.main+xml"/>
                    </Types>
                    """u8.ToArray();
                stream.Write(xml);
            }

            archive.CreateEntry("_rels/.rels");
            archive.CreateEntry("word/document.xml");
            archive.CreateEntry("word/vbaProject.bin");
        }

        var path = SubmissionTestSupport.WriteTempFile(memory.ToArray(), ".docx");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "macro.docx",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Png_exceeding_total_pixel_budget_is_rejected_as_file_type()
    {
        // 8000x4000 = 32M pixels (>25M) while each axis remains below 65535.
        var path = SubmissionTestSupport.WriteTempFile(
            OversizedDimensionPng(8000, 4000),
            ".png");
        try
        {
            var exception = await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "huge.png",
                    "image/png",
                    CancellationToken.None));
            Assert.Equal(SubmissionFailureKind.FileType, exception.Kind);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Jpeg_exceeding_total_pixel_budget_is_rejected_as_file_type()
    {
        var path = SubmissionTestSupport.WriteTempFile(
            OversizedDimensionJpeg(8000, 4000),
            ".jpeg");
        try
        {
            var exception = await Assert.ThrowsAsync<SubmissionException>(() => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "huge.jpeg",
                    "image/jpeg",
                    CancellationToken.None));
            Assert.Equal(SubmissionFailureKind.FileType, exception.Kind);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Dedicated_imagesharp_configuration_is_not_the_global_default()
    {
        Assert.NotSame(SixLabors.ImageSharp.Configuration.Default, UploadedFileInspector.ImageSharpConfiguration);
        Assert.NotNull(UploadedFileInspector.ImageSharpConfiguration.MemoryAllocator);
    }

    [Fact]
    public async Task Hashing_observes_cancellation_and_stops_reading()
    {
        var stream = new CancellableReadStream();
        using var cts = new CancellationTokenSource();
        var hash = UploadedFileInspector.HashStreamAsync(stream, cts.Token);
        Assert.True(stream.FirstRead.Wait(TimeSpan.FromSeconds(5)));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => hash);
        Assert.True(stream.ReadCount <= 2);
    }

    [Fact]
    public async Task Image_decode_cancellation_throws()
    {
        var path = SubmissionTestSupport.WriteTempFile(SubmissionTestSupport.MinimalPngBytes(), ".png");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        try
        {
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "photo.png",
                    "image/png",
                    cts.Token));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Dedicated_allocator_rejects_over_limit_allocation()
    {
        var allocator = UploadedFileInspector.ImageSharpConfiguration.MemoryAllocator;
        Assert.ThrowsAny<Exception>(() => allocator.Allocate<byte>(200 * 1024 * 1024));
    }

    [Fact]
    public async Task Wrong_namespace_relationship_is_rejected()
    {
        await AssertOoxmlRejected(
            ContentTypesXml(),
            """
            <?xml version="1.0"?>
            <Relationships xmlns="http://example.invalid/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
            </Relationships>
            """);
    }

    [Fact]
    public async Task Wrong_namespace_content_type_is_rejected()
    {
        await AssertOoxmlRejected(
            """
            <?xml version="1.0"?>
            <Types xmlns="http://example.invalid/content-types">
              <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
            </Types>
            """,
            RelationshipsXml());
    }

    [Fact]
    public async Task Valid_first_external_second_relationship_is_rejected()
    {
        await AssertOoxmlRejected(
            ContentTypesXml(),
            """
            <?xml version="1.0"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="http://evil.example/doc.xml" TargetMode="External"/>
            </Relationships>
            """);
    }

    [Fact]
    public async Task Valid_first_conflicting_second_relationship_is_rejected()
    {
        await AssertOoxmlRejected(
            ContentTypesXml(),
            """
            <?xml version="1.0"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/other.xml"/>
            </Relationships>
            """);
    }

    [Fact]
    public async Task Duplicate_relevant_relationship_is_rejected()
    {
        await AssertOoxmlRejected(
            ContentTypesXml(),
            """
            <?xml version="1.0"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
            </Relationships>
            """);
    }

    [Fact]
    public async Task Duplicate_main_part_override_is_rejected()
    {
        await AssertOoxmlRejected(
            """
            <?xml version="1.0"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
              <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
            </Types>
            """,
            RelationshipsXml());
    }

    private static string ContentTypesXml() =>
        """
        <?xml version="1.0"?>
        <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
        </Types>
        """;

    private static string RelationshipsXml() =>
        """
        <?xml version="1.0"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
        </Relationships>
        """;

    private static async Task AssertOoxmlRejected(string contentTypes, string relationships)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", contentTypes);
            WriteEntry(archive, "_rels/.rels", relationships);
            WriteEntry(archive, "word/document.xml", """
                <?xml version="1.0"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body/></w:document>
                """);
        }

        var path = SubmissionTestSupport.WriteTempFile(memory.ToArray(), ".docx");
        try
        {
            await Assert.ThrowsAsync<SubmissionException>(
                () => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "spoof.docx",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void WriteEntry(ZipArchive archive, string name, string xml)
    {
        var entry = archive.CreateEntry(name);
        using var stream = entry.Open();
        var bytes = System.Text.Encoding.UTF8.GetBytes(xml);
        stream.Write(bytes);
    }

    private sealed class CancellableReadStream : Stream
    {
        public ManualResetEventSlim FirstRead { get; } = new(false);

        public int ReadCount { get; private set; }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException("Synchronous Read would deadlock cancellation tests.");

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            ReadCount++;
            FirstRead.Set();
            // Yield so HashStreamAsync's await returns to the test thread, then wait until cancelled.
            await Task.Delay(Timeout.Infinite, cancellationToken);
            buffer.Span.Fill(1);
            return buffer.Length == 0 ? 0 : Math.Min(buffer.Length, 64);
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static byte[] OversizedDimensionPng(int width, int height)
    {
        using var image = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgb24>(1, 1);
        using var memory = new MemoryStream();
        image.Save(memory, new SixLabors.ImageSharp.Formats.Png.PngEncoder());
        var bytes = memory.ToArray();
        // IHDR width/height are big-endian at offsets 16..23 after the 8-byte signature and 8-byte chunk header.
        bytes[16] = (byte)((width >> 24) & 0xFF);
        bytes[17] = (byte)((width >> 16) & 0xFF);
        bytes[18] = (byte)((width >> 8) & 0xFF);
        bytes[19] = (byte)(width & 0xFF);
        bytes[20] = (byte)((height >> 24) & 0xFF);
        bytes[21] = (byte)((height >> 16) & 0xFF);
        bytes[22] = (byte)((height >> 8) & 0xFF);
        bytes[23] = (byte)(height & 0xFF);
        var crc = Crc32(bytes.AsSpan(12, 17));
        bytes[29] = (byte)((crc >> 24) & 0xFF);
        bytes[30] = (byte)((crc >> 16) & 0xFF);
        bytes[31] = (byte)((crc >> 8) & 0xFF);
        bytes[32] = (byte)(crc & 0xFF);
        return bytes;
    }

    private static byte[] OversizedDimensionJpeg(int width, int height)
    {
        using var image = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgb24>(1, 1);
        using var memory = new MemoryStream();
        image.Save(memory, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder());
        var bytes = memory.ToArray();
        for (var i = 0; i < bytes.Length - 8; i++)
        {
            if (bytes[i] == 0xFF && bytes[i + 1] is 0xC0 or 0xC1 or 0xC2)
            {
                bytes[i + 5] = (byte)((height >> 8) & 0xFF);
                bytes[i + 6] = (byte)(height & 0xFF);
                bytes[i + 7] = (byte)((width >> 8) & 0xFF);
                bytes[i + 8] = (byte)(width & 0xFF);
                return bytes;
            }
        }

        throw new InvalidOperationException("SOF marker not found.");
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                var mask = (crc & 1) != 0 ? 0xEDB88320u : 0u;
                crc = (crc >> 1) ^ mask;
            }
        }

        return ~crc;
    }

    private static async Task AssertInspected(byte[] bytes, string extension, string fileName, string contentType)
    {
        var path = SubmissionTestSupport.WriteTempFile(bytes, extension);
        try
        {
            var inspected = await UploadedFileInspector.InspectServiceAttachmentAsync(
                path,
                fileName,
                contentType,
                CancellationToken.None);
            Assert.Equal(contentType, inspected.DetectedContentType);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
