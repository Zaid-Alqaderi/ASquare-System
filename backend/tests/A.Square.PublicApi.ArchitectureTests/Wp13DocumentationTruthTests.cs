using System.Text.RegularExpressions;

namespace A.Square.PublicApi.ArchitectureTests;

public sealed class Wp13DocumentationTruthTests
{
    [Fact]
    public void Stale_wp13_implementation_phrases_are_absent()
    {
        var docs = Directory.GetFiles(FindDocsRoot(), "*.md", SearchOption.AllDirectories);
        Assert.NotEmpty(docs);

        string[] forbidden =
        [
            "remain deferred under Submissions",
            "Public POST routes that would persist consent remain unimplemented",
            "Only future Service Request acceptance",
            "Blob/scanner **target but not yet implemented**",
            ".asq-spool-recon.idx",
            "bounded append-only index",
            "byte-offset cursor",
        ];

        var failures = new List<string>();
        foreach (var path in docs)
        {
            var text = File.ReadAllText(path);
            foreach (var phrase in forbidden)
            {
                if (text.Contains(phrase, StringComparison.Ordinal))
                {
                    failures.Add($"{Path.GetRelativePath(FindRepoRoot(), path)}: {phrase}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Submission_requirements_records_implemented_disabled_versus_unimplemented()
    {
        var path = Path.Combine(FindDocsRoot(), "architecture", "SUBMISSION_REQUIREMENTS.md");
        var text = File.ReadAllText(path);
        Assert.Contains("### Implemented but disabled in WP13", text, StringComparison.Ordinal);
        Assert.Contains("GET /api/v1/submission-settings", text, StringComparison.Ordinal);
        Assert.Contains("streaming multipart intake", text, StringComparison.Ordinal);
        Assert.Contains("quarantine staging", text, StringComparison.Ordinal);
        Assert.Contains("idempotency", text, StringComparison.Ordinal);
        Assert.Contains("### Still unimplemented or unverified", text, StringComparison.Ordinal);
        Assert.Contains("live Azure resources", text, StringComparison.Ordinal);
        Assert.Contains("Defender/scanner", text, StringComparison.Ordinal);
        Assert.Contains("scan-result processing", text, StringComparison.Ordinal);
        Assert.Contains("email worker", text, StringComparison.Ordinal);
        Assert.Contains("internal inbox", text, StringComparison.Ordinal);
        Assert.Contains("frontend forms", text, StringComparison.Ordinal);
        Assert.Contains("Production enablement", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// D-19 itself must describe the removed parser to explain what was rejected, so the
    /// stale-claim scan covers every other document.
    /// </summary>
    [Fact]
    public void Stale_pdf_deep_parser_claims_are_absent_outside_the_d19_record()
    {
        string[] forbidden =
        [
            "PDF structural-envelope inspection in WP13",
            "PdfStructuralEnvelopeValidator",
            "bounded `/Prev` revision chain",
            "encryption rejection, and malformed-offset rejection",
        ];

        var failures = new List<string>();
        foreach (var path in Directory.GetFiles(FindDocsRoot(), "*.md", SearchOption.AllDirectories))
        {
            if (string.Equals(
                Path.GetFileName(path),
                "D-19-PDF-INTAKE-BOUNDARY.md",
                StringComparison.Ordinal))
            {
                continue;
            }

            var text = File.ReadAllText(path);
            foreach (var phrase in forbidden)
            {
                if (text.Contains(phrase, StringComparison.Ordinal))
                {
                    failures.Add($"{Path.GetRelativePath(FindRepoRoot(), path)}: {phrase}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Submission_requirements_records_the_d19_intake_boundary()
    {
        var text = File.ReadAllText(
            Path.Combine(FindDocsRoot(), "architecture", "SUBMISSION_REQUIREMENTS.md"));
        Assert.Contains("**PDF intake (WP13, D-19)** is minimal and bounded", text, StringComparison.Ordinal);
        Assert.Contains("%PDF-1.0", text, StringComparison.Ordinal);
        Assert.Contains("65,536", text, StringComparison.Ordinal);
        Assert.Contains("accepted into `PendingScan` with no safety claim", text, StringComparison.Ordinal);
        Assert.Contains("resource-isolated post-upload structural/policy validator", text, StringComparison.Ordinal);
        Assert.Contains("PdfPig/UglyToad remain absent", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Submission_requirements_records_the_sqlite_spool_ledger()
    {
        var text = File.ReadAllText(
            Path.Combine(FindDocsRoot(), "architecture", "SUBMISSION_REQUIREMENTS.md"));
        Assert.Contains("wp13-spool-v2", text, StringComparison.Ordinal);
        Assert.Contains("spool.db", text, StringComparison.Ordinal);
        Assert.Contains("spool-locks", text, StringComparison.Ordinal);
        Assert.Contains("BEGIN IMMEDIATE", text, StringComparison.Ordinal);
        Assert.Contains("Microsoft.Data.Sqlite", text, StringComparison.Ordinal);
        Assert.Contains("SQLitePCLRaw", text, StringComparison.Ordinal);
        Assert.Contains("public domain", text, StringComparison.Ordinal);
        Assert.Contains("unknown or unregistered data-root entry is preserved", text, StringComparison.Ordinal);
        Assert.Contains("public readiness fails closed", text, StringComparison.Ordinal);
        Assert.Contains("operator action is required", text, StringComparison.Ordinal);
        Assert.Contains("never adopted or deleted automatically", text, StringComparison.Ordinal);
        Assert.Contains("known ledger-backed abandoned spool cleanup", text, StringComparison.Ordinal);
        Assert.Contains("pre-existing empty `spool.db` files are rejected unchanged", text, StringComparison.Ordinal);
        Assert.Contains("canonical `sqlite_schema` manifest", text, StringComparison.Ordinal);
        Assert.Contains("Linux OFD lock support is probed at bootstrap", text, StringComparison.Ordinal);
        Assert.Contains("convert the owned database transport to the cleanup supervisor", text, StringComparison.Ordinal);
        Assert.Contains("transactionOwned: false", text, StringComparison.Ordinal);
        Assert.Contains("externally owned Npgsql transaction", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Operations_and_readme_preserve_unknown_entries_for_operators()
    {
        var operations = File.ReadAllText(
            Path.Combine(FindDocsRoot(), "architecture", "OPERATIONS_AND_TESTING.md"));
        Assert.Contains("preserves unknown or unregistered data-root entries", operations, StringComparison.Ordinal);
        Assert.Contains("Public readiness fails closed until operators respond", operations, StringComparison.Ordinal);
        Assert.Contains("never adopted or deleted automatically", operations, StringComparison.Ordinal);
        Assert.Contains("Known ledger-backed abandoned spools remain eligible", operations, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "preserves untracked entries under the spool data root until they pass the abandonment cutoff",
            operations,
            StringComparison.Ordinal);

        var readme = File.ReadAllText(Path.Combine(FindRepoRoot(), "backend", "README.md"));
        Assert.Contains("Unknown or unregistered data-root entries are preserved", readme, StringComparison.Ordinal);
        Assert.Contains("operator action is required", readme, StringComparison.Ordinal);
        Assert.Contains("never adopted or deleted automatically", readme, StringComparison.Ordinal);
        Assert.Contains("Known ledger-backed abandoned spools remain eligible", readme, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "leaves untracked entries alone until they pass the abandonment cutoff",
            readme,
            StringComparison.Ordinal);
    }

    [Fact]
    public void D19_is_recorded_and_linked_from_the_trackers()
    {
        var decision = File.ReadAllText(
            Path.Combine(FindDocsRoot(), "architecture", "decisions", "D-19-PDF-INTAKE-BOUNDARY.md"));
        Assert.Contains("id: D-19", decision, StringComparison.Ordinal);

        var systemDesign = File.ReadAllText(Path.Combine(FindDocsRoot(), "architecture", "SYSTEM_DESIGN.md"));
        Assert.Contains("| D-19   |", systemDesign, StringComparison.Ordinal);
        Assert.Contains("D-19-PDF-INTAKE-BOUNDARY.md", systemDesign, StringComparison.Ordinal);

        var rules = File.ReadAllText(Path.Combine(FindDocsRoot(), "RULES.md"));
        Assert.Contains("| D-19        |", rules, StringComparison.Ordinal);
        Assert.Contains("| D-19 |", rules, StringComparison.Ordinal);
        Assert.Contains("D-19-PDF-INTAKE-BOUNDARY.md", rules, StringComparison.Ordinal);

        var index = File.ReadAllText(Path.Combine(FindDocsRoot(), "architecture", "README.md"));
        Assert.Contains("D-19-PDF-INTAKE-BOUNDARY.md", index, StringComparison.Ordinal);
    }

    [Fact]
    public void Intake_uses_the_minimal_envelope_validator_only()
    {
        var applicationLayer = Path.Combine(
            FindRepoRoot(),
            "backend",
            "src",
            "Modules",
            "Submissions",
            "A.Square.PublicApi.Modules.Submissions.Application");
        Assert.True(File.Exists(Path.Combine(applicationLayer, "PdfIntakeEnvelopeValidator.cs")));
        Assert.False(File.Exists(Path.Combine(applicationLayer, "PdfStructuralEnvelopeValidator.cs")));

        var backend = Path.Combine(FindRepoRoot(), "backend", "src");
        foreach (var path in Directory.GetFiles(backend, "*.cs", SearchOption.AllDirectories))
        {
            Assert.DoesNotContain("PdfStructuralEnvelopeValidator", File.ReadAllText(path), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Spool_ledger_uses_microsoft_data_sqlite()
    {
        var props = File.ReadAllText(Path.Combine(FindRepoRoot(), "backend", "Directory.Packages.props"));
        Assert.Contains("Microsoft.Data.Sqlite", props, StringComparison.Ordinal);

        var infrastructure = Path.Combine(
            FindRepoRoot(),
            "backend",
            "src",
            "Modules",
            "Submissions",
            "A.Square.PublicApi.Modules.Submissions.Infrastructure");
        var ledger = File.ReadAllText(Path.Combine(infrastructure, "SqliteSpoolLedger.cs"));
        Assert.Contains("using Microsoft.Data.Sqlite;", ledger, StringComparison.Ordinal);
        Assert.Contains("BEGIN IMMEDIATE", ledger, StringComparison.Ordinal);

        var constants = File.ReadAllText(Path.Combine(infrastructure, "SqliteSpoolConstants.cs"));
        Assert.Contains("wp13-spool-v2", constants, StringComparison.Ordinal);
    }

    [Fact]
    public void ImageSharp_is_not_described_as_unconditional_apache()
    {
        var requirements = File.ReadAllText(
            Path.Combine(FindDocsRoot(), "architecture", "SUBMISSION_REQUIREMENTS.md"));
        Assert.Contains("ImageSharp", requirements, StringComparison.Ordinal);
        Assert.Contains("Split License", requirements, StringComparison.Ordinal);

        foreach (var path in Directory.GetFiles(FindDocsRoot(), "*.md", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(path);
            if (!text.Contains("ImageSharp", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.DoesNotMatch(
                new Regex("ImageSharp[^\\n]{0,80}Apache-2\\.0", RegexOptions.IgnoreCase),
                text);
        }
    }

    [Fact]
    public void Production_di_does_not_register_test_coordination_or_always_verified_readiness()
    {
        var source = File.ReadAllText(
            Path.Combine(
                FindRepoRoot(),
                "backend",
                "src",
                "Modules",
                "Submissions",
                "A.Square.PublicApi.Modules.Submissions.Infrastructure",
                "SubmissionsInfrastructureServiceCollectionExtensions.cs"));
        Assert.DoesNotContain("ISubmissionAcceptanceTestCoordination", source, StringComparison.Ordinal);
        Assert.DoesNotContain("AlwaysVerifiedQuarantineBlobReadiness", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Inspector_has_no_default_imagesharp_load_bypass()
    {
        var source = File.ReadAllText(
            Path.Combine(
                FindRepoRoot(),
                "backend",
                "src",
                "Modules",
                "Submissions",
                "A.Square.PublicApi.Modules.Submissions.Application",
                "UploadedFileInspector.cs"));
        Assert.DoesNotContain("Image.Load(", source, StringComparison.Ordinal);
        Assert.Contains("Image.LoadAsync(decoderOptions", source, StringComparison.Ordinal);
        Assert.Contains("Image.IdentifyAsync(decoderOptions", source, StringComparison.Ordinal);
    }

    [Fact]
    public void PdfPig_is_not_referenced()
    {
        var backend = Path.Combine(FindRepoRoot(), "backend");
        foreach (var path in Directory.GetFiles(backend, "*.csproj", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(backend, "Directory.Packages.props", SearchOption.AllDirectories))
            .Concat(Directory.GetFiles(backend, "packages.lock.json", SearchOption.AllDirectories)))
        {
            var text = File.ReadAllText(path);
            Assert.DoesNotContain("PdfPig", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UglyToad", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Historical_d01_through_d11_status_wording_is_unchanged()
    {
        var systemDesign = File.ReadAllText(Path.Combine(FindDocsRoot(), "architecture", "SYSTEM_DESIGN.md"));
        string[] required =
        [
            "| D-01   | English-only public launch; no translation tables                                       | Locked                                            |",
            "| D-02   | Separate public web/API and future private operations deployments                       | Locked                                            |",
            "| D-03   | No public accounts, employee auth, RBAC, admin/reviewer endpoints, or submission lookup | Locked                                            |",
            "| D-04   | Next.js App Router + ASP.NET Core 10 modular monolith + PostgreSQL 18                   | Technical baseline                                |",
            "| D-05   | 11 domain tables + notification_outbox infrastructure table                             | Technical baseline                                |",
            "| D-06   | Request fingerprint and résumé scan fields added to enforce approved workflows          | Technical correction in this design               |",
            "| D-07   | Controlled seed/data scripts until separate operations system exists                    | Locked for public-only phase                      |",
            "| D-08   | Email provider behind adapter; ACS budgeted, GoDaddy SMTP conditional                   | Provider test/approval required                   |",
            "| D-09   | PDF/DOCX, 5 MiB and rate/cache defaults                                                 | IT/management approval and telemetry tuning       |",
            "| D-10   | Retention, privacy wording, deletion, incident and backup policy                        | Management/privacy approval required              |",
            "| D-11   | Nginx retained only where self-hosted Next.js proxy behavior is needed                  | Deployment decision before container finalization |",
        ];
        foreach (var row in required)
        {
            Assert.Contains(row, systemDesign, StringComparison.Ordinal);
        }
    }

    private static string FindDocsRoot() => Path.Combine(FindRepoRoot(), "docs");

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "docs", "architecture", "API_CONTRACT.md"))
                && File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root was not found from the architecture test output.");
    }
}
