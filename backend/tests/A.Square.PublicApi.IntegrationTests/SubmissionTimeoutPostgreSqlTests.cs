using System.IO.Compression;
using System.Net;
using System.Text;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionTimeoutPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public SubmissionTimeoutPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Stalled_blob_upload_times_out_and_releases_permit()
    {
        const string slug = "wp13-timeout-career";
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Blob:StageTimeoutSeconds"] = "1",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, slug);
        harness.Controls.BlobStageDelay = TimeSpan.FromSeconds(5);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            slug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, harness.Trace.Count("Permit"));
    }

    [Fact]
    public async Task Stalled_blob_delete_uses_independent_cleanup_token()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { FailNextInsert = true });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, "wp13-timeout-delete");
        harness.Controls.BlobDeleteDelay = TimeSpan.FromMilliseconds(100);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            "wp13-timeout-delete",
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.True(harness.Trace.Count("BlobDelete") >= 1);
    }

    [Fact]
    public async Task Request_cancellation_after_staging_compensates_when_uncommitted()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, "wp13-cancel-career");
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            "wp13-cancel-career",
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var cts = new CancellationTokenSource();
        var send = harness.Client.SendAsync(request, cts.Token);
        Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));

        cts.Cancel();
        harness.Controls.PostBlobStageBarrier.Set();
        try
        {
            using var response = await send;
            Assert.True(response.StatusCode is HttpStatusCode.ServiceUnavailable or (HttpStatusCode)499);
        }
        catch (OperationCanceledException)
        {
            // HttpClient may abort before a ProblemDetails response is delivered.
        }

        Assert.True(harness.Trace.Count("BlobStage") >= 1);
    }

    [Fact]
    public async Task MultipartBodyTimeout_cancels_stalled_body_read()
    {
        const string slug = "wp13-multipart-timeout";
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Multipart:MultipartBodyTimeoutSeconds"] = "1",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, slug);
        harness.Controls.MultipartReadDelay = TimeSpan.FromSeconds(5);

        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            slug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task DbTimeout_cancels_stalled_acceptance_insert()
    {
        const string slug = "wp13-db-timeout";
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Acceptance:DbTimeoutSeconds"] = "1",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, slug);

        var acquired = new ManualResetEventSlim(false);
        var continueBarrier = new ManualResetEventSlim(false);
        harness.TestCoordination.AdvisoryLockAcquiredSignal = acquired;
        harness.TestCoordination.AdvisoryLockContinueBarrier = continueBarrier;
        try
        {
            var sendTask = harness.Client.SendAsync(
                SubmissionTestSupport.CreateCareerApplicationMessage(
                    slug,
                    Guid.NewGuid(),
                    SubmissionTestSupport.BaseCareerScalars()));
            Assert.True(acquired.Wait(TimeSpan.FromSeconds(30)));
            using var response = await sendTask;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        finally
        {
            continueBarrier.Set();
            harness.TestCoordination.Reset();
        }
    }
}

public sealed class UploadedFileInspectorStructuralTests
{
    [Fact]
    public void Magic_only_pdf_rejected_for_service_and_career()
    {
        var bytes = "%PDF-"u8.ToArray();
        AssertRejected(bytes, ".pdf", "application/pdf", service: true);
        AssertRejected(bytes, ".pdf", "application/pdf", service: false);
    }

    [Fact]
    public void Magic_only_png_and_jpeg_rejected_for_service_only()
    {
        AssertRejected(SubmissionTestSupport.MinimalPngBytes()[..8], ".png", "image/png", service: true);
        AssertRejected(SubmissionTestSupport.MinimalJpegBytes()[..4], ".jpeg", "image/jpeg", service: true);
        AssertRejected(SubmissionTestSupport.MinimalPngBytes()[..8], ".png", "image/png", service: false);
    }

    [Fact]
    public void Truncated_pdf_and_docx_rejected()
    {
        var truncatedPdf = SubmissionTestSupport.MinimalPdfBytes()[..20];
        AssertRejected(truncatedPdf, ".pdf", "application/pdf", service: true);
        AssertRejected(SubmissionTestSupport.MinimalDocxBytes()[..100], ".docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document", service: true);
    }

    [Fact]
    public void Empty_ooxml_relationships_rejected()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", MinimalContentTypesXml("word/document.xml"));
            WriteEntry(archive, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>");
            WriteEntry(archive, "word/document.xml", "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"></w:document>");
        }

        AssertRejected(memory.ToArray(), ".docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document", service: true);
    }

    [Fact]
    public void Misleading_content_type_rejected_even_with_valid_structure()
    {
        var path = SubmissionTestSupport.WriteTempFile(SubmissionTestSupport.MinimalPdfBytes(), ".pdf");
        try
        {
            Assert.Throws<SubmissionException>(
                () => UploadedFileInspector.InspectServiceAttachmentAsync(
                    path,
                    "brief.pdf",
                    "application/octet-stream",
                    CancellationToken.None).GetAwaiter().GetResult());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Malformed_main_part_rejected()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", MinimalContentTypesXml("word/document.xml"));
            WriteEntry(archive, "_rels/.rels", RootRels("word/document.xml"));
            WriteEntry(archive, "word/document.xml", "<not-xml");
        }

        AssertRejected(memory.ToArray(), ".docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document", service: true);
    }

    [Fact]
    public void Aggregate_decompression_abuse_rejected()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", MinimalContentTypesXml("word/document.xml"));
            WriteEntry(archive, "_rels/.rels", RootRels("word/document.xml"));
            var entry = archive.CreateEntry("word/document.xml", CompressionLevel.Optimal);
            using var stream = entry.Open();
            stream.Write(new byte[8_000_000]);
        }

        AssertRejected(memory.ToArray(), ".docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document", service: true);
    }

    [Fact]
    public void Career_rejects_service_only_formats()
    {
        AssertRejected(SubmissionTestSupport.MinimalPptxBytes(), ".pptx",
            "application/vnd.openxmlformats-officedocument.presentationml.presentation", service: false);
        AssertRejected(SubmissionTestSupport.MinimalXlsxBytes(), ".xlsx",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", service: false);
    }

    [Fact]
    public void Relationship_type_and_target_on_different_elements_rejected()
    {
        var rels = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/unrelated.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="word/document.xml"/>
            </Relationships>
            """;
        AssertRejectedOoxml(rels, MinimalContentTypesXml("word/document.xml"));
    }

    [Fact]
    public void External_TargetMode_relationship_rejected()
    {
        var rels = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml" TargetMode="External"/>
            </Relationships>
            """;
        AssertRejectedOoxml(rels, MinimalContentTypesXml("word/document.xml"));
    }

    [Fact]
    public void Mismatched_content_types_override_rejected()
    {
        var types = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
            </Types>
            """;
        AssertRejectedOoxml(RootRels("word/document.xml"), types);
    }

    [Fact]
    public void Dot_segment_collision_in_relationship_target_rejected()
    {
        AssertRejectedOoxml(RootRels("./word/document.xml"), MinimalContentTypesXml("word/document.xml"));
    }

    [Fact]
    public void Parent_segment_in_relationship_target_rejected()
    {
        AssertRejectedOoxml(RootRels("word/../word/document.xml"), MinimalContentTypesXml("word/document.xml"));
    }

    [Fact]
    public void Percent_encoded_relationship_target_rejected()
    {
        AssertRejectedOoxml(RootRels("word%2fdocument.xml"), MinimalContentTypesXml("word/document.xml"));
    }

    private static void AssertRejectedOoxml(string relsXml, string contentTypesXml)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", contentTypesXml);
            WriteEntry(archive, "_rels/.rels", relsXml);
            WriteEntry(archive, "word/document.xml", "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"></w:document>");
        }

        AssertRejected(
            memory.ToArray(),
            ".docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            service: true);
    }

    private static void AssertRejected(byte[] bytes, string extension, string contentType, bool service)
    {
        var path = SubmissionTestSupport.WriteTempFile(bytes, extension);
        try
        {
            if (service)
            {
                Assert.Throws<SubmissionException>(
                    () => UploadedFileInspector.InspectServiceAttachmentAsync(
                        path,
                        $"file{extension}",
                        contentType,
                        CancellationToken.None).GetAwaiter().GetResult());
            }
            else
            {
                Assert.Throws<SubmissionException>(
                    () => UploadedFileInspector.InspectCareerCvAsync(
                        path,
                        $"file{extension}",
                        contentType,
                        CancellationToken.None).GetAwaiter().GetResult());
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string MinimalContentTypesXml(string mainPart) =>
        $$"""
          <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
          <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
            <Override PartName="/{{mainPart}}" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
          </Types>
          """;

    private static string RootRels(string target) =>
        $$"""
          <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
          <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
            <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="{{target}}"/>
          </Relationships>
          """;

    private static void WriteEntry(ZipArchive archive, string name, string xml)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
        using var stream = entry.Open();
        stream.Write(Encoding.UTF8.GetBytes(xml));
    }
}
