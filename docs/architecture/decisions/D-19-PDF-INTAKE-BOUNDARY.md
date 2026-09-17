---
title: "D-19 — WP13 PDF intake boundary"
status: "Locked architecture — additive WP13 intake boundary; custom structural parser removed"
id: D-19
date: 2026-08-22
checkpoint: WP13-correction
---

# D-19: WP13 PDF intake boundary

## Status

Locked additive architecture. Owner-approved. Supersedes only conflicting WP13 PDF-intake claims. Historical **D-01 through D-11** statuses remain unchanged. Checkpoint 12A records **D-15 through D-18** remain authoritative for privacy, providers, runtime controls, and internal workflow.

## Context

WP13 public acceptance streams Career CVs and Service attachments into private quarantine and durable `PendingScan`. An earlier WP13 draft performed deep custom PDF structural-envelope parsing (xref, trailer, catalog, page tree, encryption rejection) inside the public API process. That approach is rejected: it is not a substitute for malware scanning or resource-isolated structural/policy validation, and it incorrectly rejected envelope-valid encrypted PDFs at intake.

## Decision

### 1. WP13 PDF intake is minimal and bounded

WP13 intake may perform only:

- allowed `.pdf` extension;
- exact per-file and aggregate streaming byte limits;
- exact byte-zero header `%PDF-1.0` through `%PDF-1.7` or `%PDF-2.0`, followed by `LF` or `CRLF` (reject BOM and bare `CR`);
- bounded tail/ring buffer of at most 65,536 bytes;
- final `%%EOF` followed only by permitted PDF whitespace (`NUL`, tab, `LF`, form feed, `CR`, space);
- asynchronous incremental SHA-256 in the streaming/spool path;
- server-assigned `application/pdf`;
- cancellation and inspection-deadline enforcement;
- private quarantine staging;
- durable `PendingScan`.

WP13 must **not** parse or claim: xref tables or streams; trailers or `/Prev`; `/XRefStm`; catalogs or page trees; object streams; rendering/content safety; script/action safety; absence of encryption; absence of malware; general structural validity.

The custom `PdfStructuralEnvelopeValidator` is **removed** rather than expanded. No PDF package is introduced. PdfPig/UglyToad remain absent.

### 2. Acceptance means quarantine + PendingScan, not Clean

Durable acceptance of a file-bearing submission means:

- bytes are in private quarantine;
- security state is `PendingScan`;
- the public `201` receipt remains the original safe wording (received; subject to automated security checks).

Acceptance does **not** mean the PDF is structurally valid, malware-free, unencrypted, or reviewer-eligible as Clean.

Envelope-valid encrypted PDFs **must** be accepted into `PendingScan` with **no** safety claim.

Obviously malformed envelope input (bad/missing header, missing/non-terminal EOF, disallowed trailing bytes, size overrun, cancellation) is rejected before durable acceptance.

### 3. Clean requires two independent authorities (later slices)

Submission-level Clean later requires **both**:

1. Microsoft Defender for Storage malware approval (`No threats found`);
2. resource-isolated post-upload structural/policy validation.

Encryption determination belongs to that later structural/policy validator, **not** WP13 intake. Structural/policy validation must run in a resource-isolated later worker/process, not as a custom parser inside the public API.

Exact future outcomes (document now; implement later):

| Authoritative outcome | `security_status` | `business_status` |
| --------------------- | ----------------- | ----------------- |
| Malware malicious | `SecurityRejected` | `null` |
| Structural/policy reject (including encryption policy) | `SecurityRejected` (optional future additive rejection category via **new** migration only) | `null` |
| Terminal scanner/provider failure after policy | `ScanFailed` | `null` |
| Technical timeout / max `PendingScan` age | `ScanFailed` (**D-15** non-waivable) | `null` |
| Defender approve **and** structural/policy pass | file Clean; submission `Clean` when all required files Clean | `Submitted` in the same transaction as staff outbox |

Rejected-submission notifications remain deferred. Do not edit `AddSubmissionFoundation` or any historical migration.

### 4. Production enablement remains gated

Production submission switches remain **false** until both Clean authorities, scan-result/result processing, and Clean-gated internal access are operational. WP13 implements public acceptance adapters fail-closed; Defender processing, the isolated structural/policy validator, and email workers remain target. The protected Website inbox and Internal proxy are implemented but launch-gated by those Clean authorities.

## Consequences

- [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §6.4 PDF language is superseded for WP13 intake by this decision.
- [`D-16`](D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md) Clean gate (Defender **and** structural validation) is clarified: structural/policy is post-upload and isolated.
- Deep-parser tests tied to xref/trailer/encryption rejection are removed and replaced with minimal envelope tests.
- Temporary spool ledger design (SQLite instance-local, OS lock-slot fencing) is an additive WP13 correction documented alongside this intake boundary; it does not reopen D-01–D-11.

## Non-goals

- Implementing Defender, the isolated structural/policy validator, scan-result workers, email workers, D-18 workflow, DSR tooling, frontend forms, or production enablement in this correction batch.
