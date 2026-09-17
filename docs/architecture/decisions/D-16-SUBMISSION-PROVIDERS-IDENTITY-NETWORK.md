---
title: "D-16 — Submission providers, identity, and network"
status: "Locked architecture — selected providers; WP13 quarantine adapter implemented fail-closed; live Azure/scanner/email/Entra evidence gated"
id: D-16
date: 2026-08-17
checkpoint: 12A
---

# D-16: Submission storage topology, malware scanning, transactional email, identity, and networking

## Status

Locked architecture for Checkpoint 12A. Azure Blob Storage remains the locked storage **technology** (`SYSTEM_DESIGN.md` §4.1). This record decides topology and operations, not whether Blob is used. Microsoft Defender for Storage on-upload malware scanning, Azure Communication Services Email, and Microsoft Entra ID (P1 or Microsoft 365 Business Premium for every internal-portal user) are **selected**.

Implementation of live storage accounts, scanners, email workers, Event Grid subscriptions, the internal Host, and Conditional Access is **target but not yet implemented**. **WP13 additive implementation status:** the public-acceptance quarantine Blob adapter, private-container readiness probe, finite Blob leases, and fail-closed production switches are implemented. Adapters do not mean Azure resources, Defender scanning, or ACS Email are live. Live tenant, domain, mailbox, license, region, and private-endpoint evidence remain **live tenant/domain/provider verification gates**. Exact scan-cap GB/month, retry counts, and session timings are **staging-finalized numerical tuning** (**D-17**).

Historical **D-08** retains its exact status: “Provider test/approval required”. D-08 recorded ACS as budgeted and GoDaddy SMTP as conditional. This record is the additive production selection: ACS Email with Microsoft Entra / managed-identity authentication. GoDaddy/Microsoft 365 may remain the human-mailbox and DNS platform. GoDaddy mailbox SMTP / Basic Auth is **not** the production automation path.

Historical **D-13** remains authoritative for the public/internal Host boundary. This record selects the identity product and the initial remote-access network shape that D-13 left gated.

## Context

Checkpoint 10A required working private storage, malware scanning, a configured confirmation-email path, authenticated internal access, and a separate public/internal boundary before enablement. Provider products were not locked. This record locks those products and topologies.

## Decision

### 1. Private submission storage (locked topology)

Dedicated Azure Storage account:

- Kind: StorageV2 (general-purpose v2), Standard.
- Block blobs.
- Hierarchical namespace **disabled** (not Azure Data Lake Gen2).
- Separate from public portfolio/media assets and from backups.
- Same approved Azure region as the application and PostgreSQL, subject to the **D-15** cross-border transfer gate. Do not invent the region.

Private containers:

| Container | Contents |
| --------- | -------- |
| `submission-quarantine` | Staged uploads, `PendingScan`, failed, rejected, malicious (until byte-retention clock), and orphaned files |
| `submission-clean` | Only files that are submission-level eligible as Clean after authoritative scan **and** isolated post-upload structural/policy validation (**D-19**) |

The clean container is excluded from repeat on-upload malware scanning (suffix/prefix filter on that container). Quarantine is the only on-upload scan surface.

**Structural validation clarification (D-19):** the "structural validation" required for `submission-clean` eligibility is a **post-upload, resource-isolated** structural/policy validator running in its own worker/process, not a parser inside the public API. Encryption determination for PDFs belongs to that validator. WP13 intake performs only the minimal bounded envelope checks in [`D-19`](D-19-PDF-INTAKE-BOUNDARY.md) and makes no claim about encryption, structural validity, or malware; an envelope-valid encrypted PDF is accepted into `PendingScan` with no safety claim. The isolated validator remains **target but not yet implemented**.

Flow (**WP13 implements steps 1–2 fail-closed; remaining steps target but not yet implemented**):

1. Stream upload to `submission-quarantine` with a generated opaque storage key (no original filename in the blob name).
2. Commit the submission transaction (metadata + fingerprint + reference + receipt outbox; `PendingScan` when files exist).
3. Defender for Storage on-upload scanning runs on the quarantine blob.
4. Validate the authoritative scan event (Event Grid payload; Log Analytics for operations/audit).
5. If `No threats found` **and** the isolated structural/policy validator passes, copy/promote to `submission-clean`.
6. Update the database atomically (file `scan_status`, submission security/business coupling, staff-review outbox when submission-level Clean + `Submitted`).
7. Delete the quarantine copy after successful promotion.
8. Reconcile failures, duplicates, and orphans. Compensating delete applies when the request fails before database commit.

Security (non-waivable):

- Anonymous / public blob access disabled (`allowBlobPublicAccess = false`). [Anonymous read access overview](https://learn.microsoft.com/en-us/azure/storage/blobs/anonymous-read-access-overview).
- Shared Key authorization disabled (`allowSharedKeyAccess = false`). [Prevent Shared Key authorization](https://learn.microsoft.com/en-us/azure/storage/common/shared-key-authorization-prevent).
- Public Blob data-plane access disabled; private endpoint + private DNS + TLS. [Set default network access](https://learn.microsoft.com/en-us/azure/storage/common/storage-network-security-set-default-access).
- No browser Blob access, Blob CORS, public URL, or long-lived SAS.
- Microsoft-managed encryption keys initially. [Storage service encryption](https://learn.microsoft.com/en-us/azure/storage/common/storage-service-encryption). No customer-managed keys and no client-side encryption initially.
- Blob **versioning disabled**. Submission-container **snapshot creation prohibited**. Blob **soft delete: seven days**. Soft-deleted bytes are inaccessible to public/internal application identities and ordinary staff. Recovery-copy expiry is monitored and tested. See **D-15** §5. Do not treat Blob versioning as the seven-day recovery control.
- Opaque immutable storage keys. Verify storage key, checksum, object ETag (not Blob versioning), container, and promotion ordering before treating a file as Clean.

Managed identities (least privilege; no identity receives unnecessary cross-container authority):

| Identity | Authority |
| -------- | --------- |
| Public Host | Quarantine **write** and compensating **delete** only |
| Scan processor | Quarantine **read/delete** and clean **write** |
| Internal Host | Clean **read** only |
| Deployment identity | Provisioning only |
| Emergency access | Time-limited and audited |

### 2. Malware scanning (locked product)

Select **Microsoft Defender for Storage on-upload malware scanning**. [Introduction to malware scanning](https://learn.microsoft.com/en-us/azure/defender-for-cloud/introduction-malware-scanning). [On-upload malware scanning](https://learn.microsoft.com/en-us/azure/defender-for-cloud/on-upload-malware-scanning).

- Disable sensitive-data discovery initially.
- Event Grid is the near-real-time signal. Log Analytics is the operational/audit source.
- Blob index tags are diagnostic only, never authoritative for Clean/Malicious decisions.
- No file content in events.

**Event Grid custom-topic public-ingress exception (documented Microsoft constraint):** Defender for Storage cannot deliver scan results to an Event Grid topic that only accepts private-endpoint connections; the custom topic must allow access from public IP addresses. [Set up automated remediation](https://learn.microsoft.com/en-us/azure/defender-for-cloud/defender-for-storage-configure-malware-scan). Publishing and delivery remain authenticated. The topic is not a substitute for Blob public access. Dead-letter and monitor undelivered scan events. This exception does **not** reopen public Blob access.

Authoritative Defender `scanResultType` values include `No threats found`, `Malicious`, `Error`, and `Not scanned` ([malware scanning results](https://learn.microsoft.com/en-us/azure/defender-for-cloud/introduction-malware-scanning)).

Outcome mapping to submission/file state:

| Authoritative result | Mapping |
| -------------------- | ------- |
| No threats found **and** isolated structural/policy validation pass | File Clean; submission Clean only when every required file is Clean |
| Malicious | Submission `SecurityRejected`; `business_status` remains null |
| Error, not scanned, timeout, or missing authoritative event after policy | `ScanFailed` when retry class is exhausted; otherwise remain `PendingScan` |
| Stale, unsupported, or unverified event | Remain non-Clean and alert |
| Event Grid outage | Remain `PendingScan` until the staging-approved maximum scan age, then auto-transition to `ScanFailed` (**D-15**; age is **D-17** staging-finalized) |
| Scanner unhealthy | Disable the affected public submission switch (fail closed) |
| Monthly scan cap reached | Stop attachment-bearing acceptance; fail closed |

The cap **must** be configured. The exact GB/month cap is **staging-finalized**. Alert at 75% and 100% of cap. Monitor scanned bytes, oldest pending age, errors, stale events, and reconciliation. Persisted `PendingScan` that exceeds the staging-approved maximum scan age **must** become `ScanFailed`; that transition is non-waivable.

Zero-attachment Service Requests skip scanning and may become `Clean` + `Submitted` in the acceptance transaction ([`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §5.3).

### 3. Transactional email (locked product)

Select **Azure Communication Services Email**. Authenticate with Microsoft Entra ID / managed identity. No ACS access key, connection string, mailbox password, or SMTP credential in production. [ACS authentication](https://learn.microsoft.com/en-us/azure/communication-services/concepts/authentication). [Send email](https://learn.microsoft.com/en-us/azure/communication-services/quickstarts/email/send-email). [Managed identity](https://learn.microsoft.com/en-us/azure/communication-services/how-tos/managed-identity).

GoDaddy/Microsoft 365 may remain the human-mailbox and DNS platform. Do **not** use GoDaddy mailbox SMTP or Basic Auth for automated production email. GoDaddy documents that enabling SMTP Authentication can disable organization-wide security defaults and that SMTP AUTH is intended for devices/apps ([Enable SMTP Authentication](https://www.godaddy.com/help/enable-smtp-authentication-40981)). Microsoft recommends disabling SMTP AUTH in Exchange Online except for mailboxes that still require it ([Authenticated client SMTP submission](https://learn.microsoft.com/en-us/exchange/clients-and-mobile-in-exchange-online/authenticated-client-smtp-submission)).

Domain pattern (do not invent the company root domain):

- Dedicated sending domain: `notify.<company-domain>`
- Initial MailFrom: `donotreply@notify.<company-domain>` (ACS default MailFrom username is DoNotReply until additional senders are added; [Add custom verified domains](https://learn.microsoft.com/en-us/azure/communication-services/quickstarts/email/add-custom-verified-domains))
- Display name: `A Square`
- Human-monitored owner-approved Reply-To mailbox (exact address is a **live verification gate**)
- Additional senders deferred

DNS (**live verification gate**; [sender authentication](https://learn.microsoft.com/en-us/azure/communication-services/concepts/email/email-domain-and-sender-authentication), [custom domains](https://learn.microsoft.com/en-us/azure/communication-services/quickstarts/email/add-custom-verified-domains), [troubleshooting](https://learn.microsoft.com/en-us/azure/communication-services/concepts/email/email-domain-configuration-troubleshooting)):

- Domain ownership, SPF, and both ACS DKIM records (DKIM and DKIM2) must verify.
- DMARC is required. [Configure DMARC](https://learn.microsoft.com/en-us/defender-office-365/email-authentication-dmarc-configure). ACS best practice treats `p=none` as transitional ([ACS sender-authentication best practices](https://learn.microsoft.com/en-us/azure/communication-services/concepts/email/email-authentication-best-practice)).
- `p=none` allowed only during validation/staging.
- Production requires at least `p=quarantine; pct=100`.
- Move to `p=reject` after monitored alignment evidence.

Timing (unchanged locked lifecycle):

- Receipt outbox record is transactional with accepted submission and may send before scanning completes.
- Staff notification is eligible only after `Clean` + `Submitted`.
- Zero-attachment Service Request may queue both at acceptance.
- Email failure never rolls back acceptance.

Content:

- No attachments, CV content, user-authored description, credentials, tokens, or sensitive URL parameters.
- Staff email contains reference, type, safe classification, and an authenticated internal-portal link.
- Disable open/click engagement tracking (`EmailEngagementTrackingReportReceived` is not used).

Delivery:

- Store provider message ID and correlation.
- Consume authenticated ACS Event Grid delivery reports (`Microsoft.Communication.EmailDeliveryReportReceived`). Official statuses: `Delivered`, `Suppressed`, `Bounced`, `Quarantined`, `FilteredSpam`, `Expanded`, `Failed`. [ACS email events](https://learn.microsoft.com/en-us/azure/event-grid/communication-services-email-events).
- Validate, deduplicate, and tolerate out-of-order delivery events.
- Do not retry hard bounces (`Bounced`) or suppressed recipients (`Suppressed`).
- Durable **at-least-once** dispatch. Do **not** claim exactly-once email delivery.
- Retry only transient failures, respect `Retry-After`, use bounded backoff/jitter, dead-letter, and audited replay. Exact attempts/timing remain **D-17** staging values.

### 4. Internal identity (locked product; live tenant verification)

- Use the company’s **single** Microsoft Entra tenant.
- Require **Microsoft Entra ID P1** or **Microsoft 365 Business Premium** for every internal-portal user. Conditional Access requires P1; Business Premium includes P1. [Entra licensing](https://learn.microsoft.com/en-us/entra/fundamentals/licensing). [ID Governance licensing fundamentals](https://learn.microsoft.com/en-us/entra/id-governance/licensing-fundamentals). Entra Free / security defaults are **not** a production fallback.
- Verify the live GoDaddy-managed tenant, licensing, admin capability, and domain (**live verification gate**). Do not invent tenant IDs or domains.
- No local passwords, public registration, personal Microsoft accounts, guest accounts, or shared reviewer logins.

### 5. Internal network and remote access (locked shape)

- Separate internal portal and Internal API deployment (**D-13**).
- Dedicated hostname pattern `portal.<company-domain>` (exact domain is a live verification gate).
- Separate app registrations, managed identities, settings, logs, and enablement.
- No public Host `/admin`, `/internal`, rewrite, feature flag, or assembly exposure of reviewer APIs.

Remote access:

- HTTPS internet access is permitted for authorized remote staff.
- Entra authentication is enforced at the platform boundary.
- No VPN / private inbound endpoint is required **initially** for the portal.
- Anonymous application/API access is rejected. URL knowledge grants no access.
- Data-plane PostgreSQL and Blob access remains private through VNet integration / private endpoints.
- Browsers never contact PostgreSQL or Blob directly.
- Disable FTP/basic deployment credentials and restrict the deployment/SCM surface.

### 6. Conditional Access (locked controls; session numbers staging-finalized)

- Require MFA for every portal user from every location. Do not bypass MFA for office or “trusted” networks.
- Block legacy authentication.
- Require phishing-resistant MFA for tenant administrators. [Require phishing-resistant MFA for admins](https://learn.microsoft.com/en-us/entra/identity/conditional-access/policy-admin-phish-resistant-mfa). [Authentication strengths](https://learn.microsoft.com/en-us/entra/identity/authentication/concept-authentication-strengths).
- Roll out report-only, validate, then enforce.
- Session timing is **staging-finalized**.
- Entra ID P2 risk policies are optional, not launch-required.

Authorization:

- Enterprise application requires assignment.
- Direct user-to-application-role assignment is prohibited.
- Role and Department-scope access is granted only through mapped **non-nested** security groups. Nested groups are prohibited.
- Immutable Entra security-group **object IDs** are the Department-scope authority. Group display names are descriptive only. Do not invent live group names or object IDs.
- The Internal Host receives an environment-specific, deployment-reviewed mapping of `(groupObjectId, applicationRole, departmentId)` as specified in **D-18**. `departmentId` is the stable internal Department ID.
- The access token must contain the expected application role **and** the mapped group object ID. Missing group claims, unknown group IDs, and group-claim overage **fail closed** at launch. No on-demand Microsoft Graph fallback at initial launch.
- Authorization evaluates the exact mapped tuple. Never combine every role with every Department appearing independently in the token.
- Internal API enforces role and Department scope with default deny. UI hiding is not authorization.
- Stable Entra tenant ID and object ID are audit authority. Display name/email are audit snapshots only.
- No infrastructure administrator automatically receives business access.

### 7. Emergency access (locked)

Follow Microsoft emergency-access guidance: [Manage emergency access accounts](https://learn.microsoft.com/en-us/entra/identity/role-based-access-control/security-emergency-access).

- Two cloud-only emergency administrator accounts.
- Separate phishing-resistant credentials.
- Excluded only from blocking Conditional Access to prevent lockout.
- No ordinary D-18 workflow roles.
- Alert on every use or change and test at least quarterly.

### 8. Provider cost and plan suitability (locked gate; no hard-coded prices)

Restore a **non-waivable** production budget/suitability gate. Do not hard-code currency prices into architecture decisions. Cost drivers that must be estimated from measured staging volume assumptions (low / base / peak monthly):

- Submission volume.
- Average and peak uploaded bytes.
- Defender scanned GB, including repeated scans and reconciliation.
- Blob capacity and operations.
- Private endpoints and network egress.
- Event Grid and Log Analytics.
- Logging and monitoring **ingestion volume** (low/base/peak): Log Analytics ingestion; Azure Monitor and related diagnostic/alert data volume.
- Logging and monitoring **retention duration** (low/base/peak): retention periods by log/telemetry category where materially different; alerting and query/retention operational impact.
- ACS requester receipts and staff notifications.
- ACS delivery events and logs.
- Entra P1 or Business Premium users.
- Public and Internal App Service resources.
- Key Vault and Azure Monitor.
- Turnstile plan and operational suitability (**D-17**: Turnstile Free is the initial launch plan; Enterprise/WAF/Bot Management/ephemeral IDs remain deferred).

Lock:

- Defender, ACS, Azure infrastructure, and Entra licensing require live estimates and owner budget approval. Primary sources: [Defender for Storage introduction](https://learn.microsoft.com/en-us/azure/defender-for-cloud/defender-for-storage-introduction), [ACS Email pricing](https://learn.microsoft.com/en-us/azure/communication-services/concepts/email-pricing), [Turnstile plans](https://developers.cloudflare.com/turnstile/plans/).
- Production cannot enable without recorded cost/suitability approval.
- Reassess before production, quarterly, and after material usage, topology, provider, plan, traffic, architecture, or price changes. Live estimates use current official pricing evidence.
- Configure available Azure budget/cost alerts.
- Record owner, evidence date, assumptions, and approved monthly envelope.

## Classification

| Item | Classification |
| ---- | -------------- |
| Blob technology, two-container topology, versioning disabled, 7-day soft delete, Defender on-upload, ACS Email + managed identity, Entra P1/Business Premium, CA MFA, emergency accounts, group-tuple authorization, cost/suitability gate | Locked architecture requirement and non-waivable production prerequisite |
| Company domain, MailFrom/Reply-To, tenant ID, licenses, Azure region, private-endpoint wiring, DNS verification, live cost estimates and owner budget approval | Live tenant/domain/provider verification gate |
| Scan cap GB/month, outbox retry cadence, CA session length, maximum `PendingScan` age | Staging-finalized numerical tuning |
| Storage account, workers, Event Grid, internal Host, CA policies, group mapping values | Target but not yet implemented |

## Consequences

- Attachment-accepting public switches stay off until quarantine/clean containers, Defender, Event Grid, and fail-closed cap monitoring exist.
- Mail-dependent enablement stays off until ACS domain/SPF/DKIM/DMARC evidence exists.
- All public submission switches stay off until the Entra-backed minimum inbox exists (**D-13** + **D-18**).
- Public switches stay off until recorded cost/suitability approval exists (§8).
- D-08’s historical row is unchanged; this record is the production selection that D-08 anticipated.

## Related

- [`D-13-INTERNAL-BOUNDARY.md`](D-13-INTERNAL-BOUNDARY.md)
- [`D-15-PRIVACY-RETENTION.md`](D-15-PRIVACY-RETENTION.md)
- [`D-17-SUBMISSION-RUNTIME-CONTROLS.md`](D-17-SUBMISSION-RUNTIME-CONTROLS.md)
- [`D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](D-18-INTERNAL-WORKFLOW-PERMISSIONS.md)
- [`INTERNAL_SUBMISSION_SYSTEM.md`](../INTERNAL_SUBMISSION_SYSTEM.md)
- [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §7, §14–§15.2
