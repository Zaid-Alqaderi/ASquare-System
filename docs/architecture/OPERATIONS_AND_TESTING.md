---
title: "Operations and Testing"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API only"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# Operations and Testing

Reliability, observability, health, alerts, backup and recovery, email policy, test layers, and release gates.

> **Scope:** Public website and public ASP.NET Core API operations. **WP13** implements public-acceptance adapters with production switches false. Scan-result workers, receipt/email delivery, and internal inbox operations remain **target**. Selected providers: **D-16**. Staging-finalized numbers: **D-17**. Remaining live gates: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §15.

## 12. Reliability, Observability & Operations

### 12.1 Reliability mechanisms

| **Concern**               | **Mechanism**                                                      | **Failure behavior**                                      |
| ------------------------- | ------------------------------------------------------------------ | --------------------------------------------------------- |
| Notification outage       | Transactional outbox + bounded retry                               | Submission remains accepted; alert on dead letter         |
| Duplicate retry           | Idempotent receiver + unique constraint                            | Original safe result returned                             |
| Database outage           | Readiness failure, safe 503, no false confirmation                 | Visitor can retry later with same key                     |
| Blob failure              | Fail before database acceptance or compensate                      | No submission is confirmed without required file metadata |
| Scan delay/failure        | Pending/Failed scan state and alert                                | File never becomes reviewable until Clean                 |
| Deployment/schema failure | Reviewed artifact, staging rehearsal, backup, rollback/forward-fix | Restore service without ad-hoc schema edits               |
| Content inconsistency     | Parent-aware publication queries                                   | Hidden parent always hides children                       |

### 12.2 Health, telemetry, and alerts

| **Signal** | **What to record**                                                                                                                                      | **Privacy/operations rule**                                                             |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| Liveness   | Process answers                                                                                                                                         | No dependency checks                                                                    |
| Readiness  | PostgreSQL and essential configuration; bounded storage check                                                                                           | No topology, credentials, or detailed provider errors                                   |
| Logs       | Trace ID, endpoint, outcome, error code, duration                                                                                                       | Never log bodies, file names/keys, bot tokens, full email/phone                         |
| Traces     | ASP.NET, Npgsql, Blob, email dependencies                                                                                                               | No PII attributes; sample deliberately                                                  |
| Metrics    | Latency/errors, 429s, accepted submissions, upload failures, outbox age/dead letters                                                                    | Low-cardinality labels only                                                             |
| Alerts     | 5xx spike, readiness failure, oldest outbox age, dead letters, scan failures, **D-15** 30-day Career non-terminal and Service Request inactivity alerts | Every alert has an owner and runbook; those 30-day alerts do not change deletion clocks |

### 12.3 Backup and recovery

- Enable and document PostgreSQL point-in-time restore with a **7-day** recovery target (**D-15**; Azure flexible-server default window). Extending that window is a later owner decision because backup retention must not become hidden permanent retention.

- Enable Blob **soft delete** with a **7-day** recovery window. Blob **versioning is disabled**. Submission-container snapshots are prohibited (**D-15**, **D-16**). Soft-deleted bytes are inaccessible to application identities and ordinary staff. Monitor and test recovery-copy expiry. Malicious bytes have an absolute 30-day maximum including the recovery layer (active deletion by day 23). Legal hold cannot extend malicious bytes; a hold may retain only justified, access-controlled minimal forensic metadata/hash on its separate clock.

- Test restore into an isolated environment; a configured backup that has never been restored is not accepted evidence. Reapply the deletion ledger before normal access.

- Document DNS, certificate, Key Vault, private endpoint, and application configuration reconstruction—not only database restore.

- **Backup/recovery retention** (PostgreSQL 7-day recoverable history; Blob 7-day soft delete) defines how far back a restore can be attempted. It is not RPO and not RTO.
- **RPO** (tolerable data loss) and **RTO** (tolerable restoration time) are measured through staging restore exercises and become **owner-approved live production gates**. They are not numerically locked in Checkpoint 12A and are not automatically seven days. Do not describe them as merely “beyond” the retention window.
- The restore exercise must record maximum recoverable data loss; PostgreSQL restore/provisioning duration; Blob recovery duration; application validation duration; DNS/application recovery duration where relevant; deletion-ledger reapplication; isolation verification; owner; evidence date; accepted RPO/RTO; and escalation/rollback procedure. Public submission switches stay off until owner approval.

### 12.4 Email policy

- The sender is an `IEmailSender` adapter. Checkpoint 12A **D-16** selects Azure Communication Services Email with Microsoft Entra/managed-identity authentication. Historical **D-08** status remains “Provider test/approval required” and is not rewritten. GoDaddy/Microsoft 365 may remain the human-mailbox and DNS platform. Do not use GoDaddy mailbox SMTP or Basic Auth for automated production email.

- Domain pattern `notify.<company-domain>` with initial MailFrom `donotreply@notify.<company-domain>` and display name `A Square`. Exact root domain and Reply-To are live verification gates. SPF, both ACS DKIM records, and DMARC must verify. Production DMARC is at least `p=quarantine; pct=100`.

- Notifications contain reference and minimal summary only. Files are never attached and private storage links are never emailed by the public system. Submitter receipt may be delivered while scanning is pending. Staff mail includes an authenticated internal-system link only and is queued only after Clean/`Submitted` (except zero-attachment service requests). Disable engagement tracking. Critical operational alerts must not depend solely on ACS email.

- Retry only transient failures with bounded backoff/jitter, respect `Retry-After`, then DeadLetter and alert. Exact attempts and timing are **D-17** staging-finalized numbers. Do not retry hard bounces or suppressed recipients. Dispatch is durable at-least-once; do not claim exactly-once delivery. The former example cadence 1, 5, 20, 60, and 240 minutes is **not** a locked production schedule.

### 12.5 Provider cost and plan suitability

- Recorded provider cost/suitability approval is a **non-waivable** enablement gate (**D-16** §8): low/base/peak monthly estimates from staging volume assumptions, including logging and monitoring ingestion volume and retention duration (Log Analytics ingestion; Azure Monitor/diagnostic/alert data; retention by log/telemetry category where materially different; alerting and query/retention operational impact); owner, evidence date, assumptions, and approved envelope; Azure budget/cost alerts. Do not hard-code currency prices. Live estimates use current official pricing evidence. Reassess before production, quarterly, and after material usage, topology, provider, plan, traffic, architecture, or price changes. Turnstile Free is the initial launch plan (**D-17**). Enterprise/WAF/Bot Management/ephemeral IDs remain deferred.

## 13. Testing & Release Gates

### 13.1 Test layers

| **Layer**        | **Scope**                               | **Required examples**                                                                            |
| ---------------- | --------------------------------------- | ------------------------------------------------------------------------------------------------ |
| Unit             | Domain and application rules            | Publication predicates, open opportunity, normalization, reference format, retry decisions       |
| Integration      | Real PostgreSQL in disposable container | Mappings, migrations, constraints, transactions, idempotency races, WP13 acceptance/order/outbox |
| Functional API   | In-process ASP.NET host                 | Current routes, DTOs, ProblemDetails, proxy trust, security headers, cache, health               |
| Storage/security | Blob adapter and malicious cases        | Private upload, generated key, checksum, cleanup, scan state, spoofed type/size                  |
| Frontend         | Components and routes                   | Loading/empty/error states, forms, filters, metadata, API-error mapping                          |
| Accessibility    | Automated + manual                      | Keyboard, focus, labels, announcements, contrast, zoom, screen reader                            |
| End-to-end       | Deployed staging                        | Both successful journeys, stale selections, closed opportunity, retries, confirmations           |
| Operations       | Staging drills                          | Migration, backup/restore, email outage, outbox retry, alert, release recovery                   |

**D-20 content synchronization gates** (WP14C+; **schema/baseline implemented in WP14D**; **public-read APIs and frontend cutover implemented in WP14E**): see [`docs/redesigned-content-source-of-truth/TEST_AND_ROLLOUT.md`](../redesigned-content-source-of-truth/TEST_AND_ROLLOUT.md) for Migration A empty new roots, Migration B legacy preflight and **seven-root baseline creation** (manifest UUIDs), **`department_catalogs.singleton_key` singleton enforcement**, aggregate-scoped pointer proofs, **typed publication-event integrity** (paired `published_event_id`, immutability triggers), service-catalog Department integrity, contact-catalog ordering, `SystemBaseline` publication events, append-only revision proofs, normative cache headers (**including** `GET /api/v1/career-opportunities` and `GET /api/v1/career-opportunities/{slug}` both `s-maxage=30`), Entra Event Hub assignment audit readiness, empty careers, and slug/catalog order tests.

### 13.2 Release-blocking scenarios

The submission/upload scenarios below are release gates for production enablement. **WP13** implements the public acceptance routes fail-closed; production switches remain false. Scan-result workers, receipt/email delivery, isolated structural validation, and frontend forms remain gated. The protected Website inbox/workflow API and Internal proxy are implemented. These bullets are not a claim that providers or workers are live.

- Concurrent identical POSTs with the same `Idempotency-Key` and fingerprint create exactly one submission and replay the stored `201` representation; no duplicate receipt or staff notification jobs.

- A service under the wrong department is rejected even when both entities exist; composite FK prevents inconsistent persisted pairs.

- An opportunity closing between render and submit produces no application or accepted file.

- Oversized, spoofed, executable, arbitrary ZIP, and malware-test files are not publicly retrievable and do not become Clean; approved OOXML packages are not rejected merely for ZIP packaging and must pass structural OOXML checks.

- A crash/failure after staged Blob upload is repaired by compensation or orphan cleanup; no storage key is committed without the durable object.

- The temp spool fails readiness closed rather than accepting uploads when its root, SQLite ledger, or lock registry cannot be created with restricted permissions, the ledger fails its integrity check, capacity ceilings are already exceeded, or the volume is below the free-space floor plus write-ahead-log headroom. Pre-existing empty `spool.db` files and canonical schema or identity mismatches are preserved unchanged and also fail readiness closed. Generic Linux filesystem and OFD-lock validation runs in CI or developer Linux runtimes; exact Azure mount/runtime behavior remains a staging gate. Spool readiness is not evidence that Azure providers are live.

- Spool reconciliation is bounded per cycle, releases per-slot operating-system locks on abnormal process exit, retries failed cleanup with recorded backoff instead of spinning, and preserves unknown or unregistered data-root entries. Public readiness fails closed until operators respond; unknown entries are never adopted or deleted automatically. Known ledger-backed abandoned spools remain eligible for bounded cleanup after the abandonment cutoff. A cycle deadline produces bounded partial work, not a fault.

- A PDF accepted into quarantine and `PendingScan` is never treated as Clean, structurally valid, unencrypted, or reviewer-eligible on the strength of intake alone (**D-19**).

- Email outage never loses an accepted submission and creates visible outbox health alerts. Receipt may send while scanning is pending; staff-review mail only after Clean/`Submitted` (except zero-attachment service requests).

- No endpoint or client bundle exposes submission lookup, storage key, checksum, private URL, stack trace, SQL, secret, or full form body.

- Public submission switches remain off until the minimum internal inbox capabilities are proven (**D-13**/**D-18**, including authorized transitions, mapped Department tuples, actor identity, `expectedVersion`, and audit) and all applicable non-waivable prerequisites in [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §14 are satisfied. Residual-risk waivers of those controls are not permitted.

- Exact byte ceilings `10000000` / `20000000` / `50000000` and OOXML structural rejection of renamed ZIP are enforced before Clean.

- Fresh-database migration and seeded public-route smoke tests pass using the exact release artifact.

- Incremental migration testing starts at `20260815021421_AddPortfolio`, verifies the pre-Careers history/data, migrates through `AddCareers` and `HardenPublicReadBackend`, then proves history, data preservation, Careers/closure constraints, exactly three production Departments, and zero Portfolio/Careers production seed additions.

- Real-PostgreSQL negative tests enforce canonical Department slugs and stored public URL schemes. Functional tests enforce explicit forwarded-proxy trust, fail-fast malformed configuration, API-owned security headers, Portfolio parser/method negatives, and safe Problem Details.

- Architecture tests compare every production project’s complete internal `A.Square` project-reference set with an exact whitelist. Only the D-PORTFOLIO-DEPT, D-CAREERS-DEPT, and (when Submissions exists) D-12 cross-module edges are permitted.

### 13.3 Definition of done

| **Gate**                | **Evidence**                                                                                                                                                  |
| ----------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Product + architecture  | Requirement and route acceptance demonstrated; empty/error states reviewed; module dependency tests pass; no internal/admin surface exists on the public Host |
| Data + security/privacy | Migration SQL, constraints, indexes, restore evidence, threat cases, log review, upload controls, secrets/network checks, and policy approvals complete       |
| Quality + operations    | Automated suites and accessibility review pass; health, dashboards, alerts, runbooks, recovery approach, and ownership are confirmed                          |
