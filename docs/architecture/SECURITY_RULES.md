---
title: "Security and Privacy Rules"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API only"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# Security and Privacy Rules

Mandatory threat controls, web/API constraints, data-plane rules, privacy boundaries, and operational limits awaiting sign-off.

> **Scope:** Public website and public ASP.NET Core API security. Internal reviewer authentication belongs to [`INTERNAL_SUBMISSION_SYSTEM.md`](INTERNAL_SUBMISSION_SYSTEM.md), **D-16**, and **D-18**. **WP13** implements public submission acceptance controls (Turnstile, limiters, streaming multipart, quarantine staging) with production enablement remaining false. Scan-result processing, workers, and the internal inbox remain deferred. Authoritative submission limits: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md). Provider products are locked by **D-16** and **D-17**.

## 11. Security & Privacy Architecture

### 11.1 Security principles

- Minimize the public attack surface: documented current read endpoints plus fail-closed WP13 submission routes. Production submission enablement stays off until the minimum internal inbox exists and **D-18** launch verification is complete. Siteverify always precedes multipart-body reading, Blob, and database writes. Career selection may be read before its body because the slug is in the URL; Service selection is read after bounded multipart streaming because its slugs are body fields, and is still validated before Blob staging or database writes.

- Deny data access by default at the network, database, storage, and application layers.

- Assume every anonymous request may be automated, malformed, duplicated, or hostile.

- Use defense in depth for file uploads; extension checks alone are never sufficient. Treat browser filenames and Content-Type as untrusted.

- Protect privacy in logs, errors, notifications, backups, and operational processes—not only in the database.

### 11.2 Threat/control matrix

| **Threat**                    | **Primary controls**                                                                                | **Release evidence**                             |
| ----------------------------- | --------------------------------------------------------------------------------------------------- | ------------------------------------------------ |
| Spam and automated abuse      | Endpoint-specific rate limits, Cloudflare Turnstile Siteverify (**D-17**), size limits, monitoring | 429/bot failure tests and staging-finalized telemetry        |
| Injection/XSS                 | EF parameterization, length/allowlist validation, output encoding, sanitized content                | Malicious input and stored-content tests         |
| Malicious CV/attachments      | Stream limits, extension + signature/MIME, OOXML/PDF/image structural checks, generated key, private container, SHA-256, malware scan | Spoofed/executable/oversized/renamed-ZIP/EICAR staging tests |
| Draft/private data disclosure | Publication predicates, no GET-by-reference, no public file URLs, safe DTOs                       | Enumeration and negative endpoint tests          |
| Duplicate submissions         | Idempotency key, canonical fingerprint, unique DB constraint, atomic outbox                         | Concurrent duplicate test                        |
| Secret exposure               | Managed identity, Key Vault, environment isolation, secret scanning                                 | Repository/image/config review                   |
| PII leakage                   | No request bodies/file names/storage keys in logs; minimal email payload; redacted traces           | Log and alert sample review                      |
| Availability attack           | Body limits, timeouts, rate limits, bounded pagination, cache, dependency isolation                 | Load/abuse tests and alerts                      |
| Supply-chain compromise       | Lockfiles, supported versions, dependency/image scanning, reviewed updates                          | CI reports and patch process                     |
| Cloud misconfiguration        | IaC/review, private endpoints/DNS, least-privilege roles, configuration validation                  | Staging network-access tests                     |

### 11.3 Web/API controls

| **Control**  | **Implementation constraint**                                                                           |
| ------------ | ------------------------------------------------------------------------------------------------------- |
| HTTPS        | Redirect/deny HTTP; HSTS in production; trust forwarded headers only from known Azure proxies           |
| CORS         | Exact production/staging origins; required methods/headers only; no wildcard with credentials. When CORS ships, allow `X-ASQ-Turnstile-Token` only from approved first-party origins (**D-17**) |
| CSRF         | No cookie-authenticated public actions; bot/origin checks and rate limits defend anonymous form abuse   |
| Headers      | CSP, nosniff, frame-ancestors/frame restriction, strict referrer policy, appropriate Permissions-Policy |
| Validation   | Allowlist enums, lengths, schemes/hosts, canonical whitespace, server-time rechecks                     |
| Errors       | Safe ProblemDetails; no stack traces, SQL, storage/provider errors, or PII                              |
| OpenAPI      | Available in development/staging; disabled or access-restricted in production                           |
| Caching      | No-store for POST/error/PII; public cache headers only on published GET responses                       |
| URL handling | HTTPS allowlist for portfolio links; server never fetches visitor-supplied URLs                      |

Current API ownership is explicit:

- The Host supplies `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, and a restrictive `Permissions-Policy` on API, Problem Details, health, and Development OpenAPI responses.
- HSTS remains production-only and HTTPS redirection remains enabled.
- CSP is not invented by this backend-only slice. The future frontend/edge integration layer owns CSP and must avoid contradictory duplicate headers.
- Forwarded headers trust no broad private range by default. Azure/Nginx deployment must configure the actual ingress proxy IPs or approved narrow CIDRs through application-owned hierarchical settings such as `ForwardedHeaders__KnownProxies__0` and `ForwardedHeaders__KnownNetworks__0`; no addresses are assumed in source. `ASPNETCORE_FORWARDEDHEADERS_ENABLED` must not be enabled because its independent framework startup filter bypasses this explicit policy; the Host rejects an enabled switch before builder creation. IPv4 configuration uses canonical four-octet dotted-decimal spelling, and legacy shorthand, hexadecimal, signed, leading-zero, or whitespace-padded forms fail startup. Configured IPv4-mapped IPv6 addresses and IPv6 CIDRs overlapping `::ffff:0:0/96` are rejected. Empty allowlists disable forwarded-header processing, `ForwardLimit` remains `1` when explicit trust is active, and no broad or automatically trusted proxy configuration is permitted.
- Stored Portfolio URLs are null or canonical absolute HTTPS. Stored ContactChannel URLs are null or type-appropriate `mailto:`, `tel:`, or HTTPS. Scheme constraints do not establish domain reputation, ownership, or authenticity; controlled content updates must verify those separately.
- CORS remains deferred until frontend integration.

### 11.4 Data-plane controls

- PostgreSQL uses private networking, TLS, environment-specific credentials, least privilege, automatic backups, and reviewed retention.

- The current public API runtime reads published content only; submission/outbox writes are deferred target architecture. It cannot mutate published content or perform internal review transitions.

- Private submission Blob containers (`submission-quarantine`, `submission-clean`) deny anonymous access. Shared Key is disabled. Stored names are opaque; original filenames never become paths. Managed identity is required. Blob versioning is disabled; snapshots are prohibited; soft delete is seven days (**D-15**, **D-16**).

- Future reviewer downloads must be authorized by the separate internal API (**D-13**) and allowed only when submission-level security state is Clean, using short-lived mediated access.

- Portfolio media uses a different container and lifecycle from submission files. The Portfolio read slice creates `portfolio_media` persistence but does not expose media, generate URLs, or implement Blob upload.

- The Careers public-read slice creates `career_opportunities` and `opportunity_skills` only. It does not create application/CV tables, accept applicant PII, implement Blob CV intake, malware scanning, consent/retention workflows, or any application endpoint. There is no spontaneous/general application workflow.

- OOXML packages (DOCX/PPTX/XLSX) require the full structural validation checklist in [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §6.3; they must not be rejected solely for ZIP-based packaging, and arbitrary ZIP archives renamed to Office extensions must never pass.

- PDF intake is a minimal bounded envelope check (**D-19**), not structural or malware validation. Accepting a PDF into quarantine and `PendingScan` is not a claim that it is structurally valid, unencrypted, or malware-free. The public API must not host a deep PDF parser; structural/policy validation is a resource-isolated post-upload worker, and Clean requires both it and Defender approval.

- The transient upload spool is a private, instance-local area outside any web root: the root and `data/` directories are created exclusively with restricted permissions, reparse points are rejected, spool directories and file names are generated opaque values, and original filenames never become paths. Its SQLite ledger file and lock registry carry the same restricted permissions, and the ledger is the only component permitted to execute spool mutation SQL. Pre-existing empty ledger files are rejected rather than initialized. A spool that cannot be bootstrapped, integrity-checked, schema-validated, OFD-probed on Linux, or given its free-space floor fails readiness closed instead of accepting uploads.

- Key Vault and managed identity prevent application secrets from being embedded in source or images.

### 11.5 File limits and operational gates

Exact submission byte constants (decimal MB; not MiB) are locked in [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §6:

| Item | Display | Bytes |
| ---- | ------- | ----- |
| CV maximum | 10 MB | `10,000,000` |
| Attachment per file | 20 MB | `20,000,000` |
| Attachment aggregate | 50 MB | `50,000,000` |

These supersede the older provisional D-09 `5 MiB` résumé figure for the submission target. D-09 historical wording remains unchanged; rate/cache numbers are **D-17** staging-finalized numerical tuning.

OOXML packages (DOCX/PPTX/XLSX) must pass the full structural validation checklist in submission requirements §6.3; arbitrary ZIP renamed to an Office extension must never pass. PDF/PNG/JPEG require coherent signature/size/checksum/malware validation before Clean. PDF intake itself is bounded to the **D-19** envelope checks; the structural/policy determination that gates Clean happens later in an isolated worker. Malware scanning product is Microsoft Defender for Storage on-upload (**D-16**).

Non-waivable production prerequisites are listed in submission requirements §14 and **cannot** be bypassed by residual-risk language. Tunable thresholds may change through a documented process; underlying controls may not be removed.

- Production gate: **D-15** locks consent copy, complete `/privacy` contents, retention, DSR, incident, Blob recovery mechanics, and backup policy. Publishing any `/privacy` page is not sufficient. The first published privacy version, DPO evidence when Article 11 applies, owner-approved RPO/RTO, and cross-border transfer record remain live gates.
- Public submissions also require the minimum secure internal inbox (**D-13**/**D-18**), mapped `(groupObjectId, applicationRole, departmentId)` authorization, and separate Career Applications / Service Requests enablement switches.
- Recorded provider cost/suitability approval is non-waivable (**D-16**).
- Remaining live/staging/deferred gates: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §15.
