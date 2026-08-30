---
title: "D-15 — Privacy, consent, retention, DSR, incidents, and backups"
status: "Locked architecture — production implementation, live legal determination, and DSR tooling remain unimplemented"
id: D-15
date: 2026-08-17
checkpoint: 12A
---

# D-15: Privacy, consent, retention, DSR, incidents, and backups

## Status

Locked architecture for Checkpoint 12A. Consent wording, versioning, `/privacy` publication contents, retention periods, DSR handling, incident/backup rules, Blob recovery mechanics, and the cross-border transfer gate are **locked architecture requirements**. They are also **non-waivable production prerequisites** before either public submission switch may be enabled.

This record does **not** claim that `/privacy`, consent capture, DSR tooling, cleanup jobs, or incident drills are implemented. Those remain **target but not yet implemented**. Live DPO/legal determination, Azure-region transfer approval, and owner-approved RPO/RTO remain **live tenant/domain/provider verification gates**. This document is operational architecture, not legal advice.

## Context

Historical **D-10** remains “Management/privacy approval required” and is not rewritten. Checkpoint 10A required owner-approved privacy wording, an immutable version, retention/deletion, DSR handling, and incident/backup policy before production enablement ([`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §14–§15.1). This record supplies those locked policies.

Foundation persistence already stores `privacy_consent_at` and `privacy_policy_version` on both submission aggregates (**already implemented foundation**). **WP13** public POST routes persist that consent when effectively enabled; production enablement switches remain **false**. `/privacy` publication, general DSR tooling, cleanup jobs, and incident drills remain unimplemented.

## Legal caveat and primary sources

A Square processes personal data of natural persons in Jordan. The authoritative statute is Jordan Personal Data Protection Law No. (24) of 2023, published by the Ministry of Digital Economy and Entrepreneurship (MODEE). Official English translation: [Official translation of the Personal Data Protection Law No. 24 of 2023](https://www.modee.gov.jo/ebv4.0/root_storage/en/eb_list_page/official_translation_of_the_personal_data_protection_law_no.24_of_2023_-_stamped-2.pdf). DPO accreditation criteria: [DPO standards](https://www.modee.gov.jo/ebv4.0/root_storage/en/eb_list_page/dpo_standards.pdf). MODEE overview: [Personal Data Protection Unit](https://www.modee.gov.jo/EN/Pages/Personal_Data_Protection_Unit?View=2201). MODEE FAQ: [FAQs_PDP](https://www.modee.gov.jo/EN/Pages/FAQs).

Relevant articles used as design constraints, not as a legal opinion:

- Article (4): Prior Consent unless a lawful exception applies; rights include access, withdrawal, correction, restriction, erasure/concealment, objection, portability, and breach awareness.
- Article (5): Prior Consent must be explicit, authenticated (written or electronic), specific as to duration and purpose, and in clear, simple, non-misleading language.
- Article (9): Inform the Data Subject before processing, including the processing period.
- Article (11): A Data Protection Officer is required in the cases listed by the Law; whether those cases apply is a **live legal determination**. Transferring databases outside Jordan can trigger the DPO requirement and must be considered explicitly.
- Article (14)–(15): Transfers, including transfers outside the Kingdom, require consent/adequacy/listed exceptions; the Controller must verify the recipient’s protection level before transfer.
- Article (20): Where a security-and-integrity breach is likely to lead to severe harm, notify affected Data Subjects within 24 hours of discovery and report to the Unit within 72 hours.

Azure backup and encryption facts used below come from Microsoft Learn, not from MODEE. They do not by themselves establish Jordan adequacy.

## Decision

### 1. Consent copy (locked)

Career Application consent (exact, immutable for this version family until a new published privacy version):

> I have read the Privacy Notice and consent to A Square collecting and processing the information and CV I submit to evaluate my application for this opportunity and contact me about it.

Service Request consent (exact, immutable for this version family until a new published privacy version):

> I have read the Privacy Notice and consent to A Square collecting and processing the information and files I submit to evaluate and respond to my service request and contact me about it.

Rules:

1. Each public form has a separate required unchecked consent checkbox. Pre-ticked consent is forbidden.
2. The checkbox label links to `/privacy`.
3. This consent is **not** marketing consent. Marketing requires a later separately approved consent if ever collected.
4. Persist the consent boolean (`true`), server UTC timestamp (`privacy_consent_at`), and privacy-policy version (`privacy_policy_version`).
5. Do **not** collect requester IP or user-agent as consent evidence by default.
6. Frontend copy is advisory; API validation that consent is `true` and that the submitted version equals the currently published version is authoritative.

### 2. Privacy-policy versioning and `/privacy` publication (locked)

- Format: `privacy-YYYY-MM-DD-vN` (example pattern only; the first production value is assigned when `/privacy` is published).
- Published versions are immutable. Corrections ship as a new version; prior versions are archived and remain resolvable for stored consent records.
- `GET /api/v1/submission-settings` exposes only the current published version. The settings example `"owner-approved-version"` remains a placeholder until the first version is published (**live verification gate**).
- Idempotency fingerprints include the consent value and the privacy-policy version ([`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §8.2).

Publishing any `/privacy` page is **not** sufficient. The published notice for the current version must include all of the following:

- Data-controller identity and contact method.
- Categories of personal data and files processed.
- Processing purposes.
- Applicable processing basis and the role of consent.
- Retention periods or the criteria used to determine them.
- Participating processors and categories of recipients.
- International transfers and safeguards.
- A concise security-control summary.
- Data-subject rights and how to exercise them.
- Required versus optional fields and the consequence of not providing required data.
- Automated decision-making / profiling status: **none at launch**.
- DPO contact information when Article 11 applies.
- The bounded Blob recovery-copy window (soft-delete, seven days; see §5).
- The absolute 30-day ceiling for malicious file bytes, including recovery copies, and that legal hold cannot extend those bytes (see §5 and §7).

### 3. DPO production gate (locked when Article 11 applies)

When legal review determines that PDPL Article (11) applies, production submission enablement additionally requires:

- Legal confirmation of the DPO requirement.
- A currently qualified, registered/accredited DPO under MODEE’s published DPO standards.
- Registry/accreditation evidence.
- Required Council approval where applicable.
- DPO independence, sufficient resources, and appropriate reporting access.
- Published DPO contact details on `/privacy`.
- Evidence retained in the production-readiness record.

Explicitly consider that transferring databases outside Jordan can trigger the DPO requirement. Do not invent a personal name or conclude here whether Article (11) currently applies.

### 4. Data-subject requests (locked operational process)

Support, through a controlled runbook rather than a public or ordinary portal button:

| Right (PDPL Art. 4(B) mapping) | Launch handling |
| ------------------------------ | --------------- |
| Access | Manual package of the requester’s own submission metadata and, where Clean, files |
| Correction | Manual, verified, auditable; no ordinary reviewer edit of submitted data (**D-18** deferred administrative correction) |
| Withdrawal | Both Career Applications and Service Requests: see §6 |
| Restriction / objection | Manual hold / processing restriction where applicable |
| Deletion / concealment | Manual per retention and legal-hold rules; no ordinary portal deletion button at launch |
| Portability | Manual export of the requester’s own data on verified request |
| Breach awareness | Incident process in §9 |

Rules:

- Response target: **15 business days** after identity is verified (operational target; not a substitute for any shorter statutory clock that counsel later identifies).
- Verify using the submitted email, the reference code, and minimum additional evidence. Do not invent a public lookup route.
- Record an auditable DSR case (without storing file contents in the case file by default).
- Do not expose another person’s data.
- Privacy Operator authority: [`D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](D-18-INTERNAL-WORKFLOW-PERMISSIONS.md). Initial operation is through the runbook because portal deletion/export remains **deferred**.

### 5. Blob recovery mechanics (locked)

Authoritative Microsoft source: [Soft delete for blobs](https://learn.microsoft.com/en-us/azure/storage/blobs/soft-delete-blob-overview).

- Blob **versioning: disabled**.
- Submission-container **snapshot creation: prohibited**.
- Blob **soft delete: seven days**.
- No previous version or snapshot may survive through an unbounded lifecycle. Enabling versioning is **not** an acceptable way to implement the seven-day window.
- Soft-deleted bytes are inaccessible to public and internal application identities and to ordinary staff.
- Recovery-copy expiry must be monitored and tested.

Distinguish **active deletion** from **inaccessible recovery-copy expiry**:

| Class | Active deletion | Recovery-copy expiry |
| ----- | --------------- | -------------------- |
| Orphan staged file | By 24 hours from upload | Within seven additional days |
| Terminal `ScanFailed` file | By seven days from terminal classification | Within seven additional days |
| Verified withdrawal and ordinary retention | Within the applicable approved deadline in §7 | Within seven additional days |
| Malicious bytes | No later than day **23** after `SecurityRejected` | No later than day **30**. This 30-day ceiling is **absolute**, including the recovery layer, and is **not** extended by legal hold. |

Minimal malicious metadata/hash may remain for 12 months under the metadata clock in §7. Malicious **bytes** must not remain, must not be restorable after day 30, and must not be retained merely because related metadata is under legal hold.

The privacy notice must disclose the bounded recovery-copy window. Restored environments remain isolated. The deletion ledger must be reapplied before normal access.

### 6. Withdrawal (locked; both submission types)

A requester or applicant may withdraw through the verified DSR process.

- If the submission has **not** been transferred or converted, actively delete its submission data and files within **30 days** of the verified withdrawal request unless legally held. Malicious bytes remain subject to the absolute 30-day ceiling in §5 and §7 and are never extended by that hold.
- If transferred to employment or project delivery, delete the **submission-system copy** according to the accepted/converted clocks in §7.
- Any downstream lawful retention belongs to the separate employment or project process and must be disclosed and governed there.
- Preserve only the approved minimal DSR/deletion audit for **24 months**.
- Withdrawal does not retroactively invalidate processing already lawfully completed.

### 7. Retention and deletion (locked)

Legal holds require owner, reason, start time, and review date. Held records are excluded from automated deletion until the hold is released or the review date is actioned, **except** as follows.

**Malicious-byte precedence (absolute; not overridden by legal hold):**

- Malicious file bytes are **never** eligible for a legal-hold extension.
- Active malicious bytes must be deleted no later than day **23** after `SecurityRejected`.
- Every soft-deleted or recovery copy of those bytes must expire no later than day **30**.
- Day 30 is absolute even when a legal hold exists.
- A legal hold may retain only the necessary minimal forensic metadata/hash, when justified and access-controlled.
- Retention of that metadata/hash follows its separately documented 12-month clock and legal-hold process.
- The bytes must not be restorable or retained merely because related metadata is under hold.

For every other record class in this section, legal hold is the only retention exception to the clocks below.

**Persisted activity** that can reset a Service Request **deletion** clock is a persisted business-status transition on the aggregate. Unrecorded mailbox communication cannot reset the deletion clock or the inactivity-alert clock.

#### Security lifecycle

| Record class | Active deletion / action | Notes |
| ------------ | ------------------------ | ----- |
| Persisted `PendingScan` exceeding the staging-approved maximum scan age | Automatically becomes `ScanFailed` | Exact age is **D-17** staging-finalized; the auto-transition is **non-waivable** |
| Terminal `ScanFailed` file bytes | 7 days from the terminal `ScanFailed` timestamp | Recovery copy expires within seven additional days |
| Associated `ScanFailed` submission ordinary personal metadata | 30 days unless legally held | |
| `SecurityRejected` unnecessary personal fields | Remove within 30 days | |
| Minimal malicious metadata/hash | 12 months | No file contents. A justified legal hold may retain only this metadata/hash, access-controlled; it never retains or restores the bytes. |
| Malicious file bytes | Absolute maximum 30 days including recovery; **not** extendable by legal hold | Active deletion no later than day 23 after `SecurityRejected`. Recovery copy expires no later than day 30 even if metadata is held. |

#### Career Applications

| Record class | Retention | Notes |
| ------------ | --------- | ----- |
| Any Career Application remaining non-terminal | Deleted no later than 12 months after `submittedAt` unless legally held | If still non-terminal **30 calendar days after `submittedAt`**, alert `CareerDecisionManager`. The alert does not change status or reset the 12-month deletion clock. An optional additional pre-expiry alert may be added operationally later; it is not the required 30-day control. Expiry does **not** invent a `Rejected` business decision. Record expiry cleanup in the deletion ledger/audit. |
| Rejected Career Application (business `Rejected`) | 6 months | Includes CV metadata; bytes follow file rules |
| Verified withdrawal (not transferred) | Active deletion within 30 days unless legal hold | §6 |
| Accepted Career Application | Delete the submission-system copy within 90 days after transfer to the employment process | Transfer is an operational event, not a public API |

#### Service Requests

Delete a **non-terminal** Service Request at the **earlier** of:

- 12 months after its last persisted business-status transition, or
- 24 months after `submittedAt`,

unless legally held.

Alert `ServiceRequestDecisionManager` after **30 calendar days without a persisted business-status transition**. For a newly submitted request, measure that first 30-day period from `submittedAt`. A successfully persisted business-status transition resets **only** this inactivity-alert clock. Mailbox messages, comments not stored as status transitions, file access, notifications, and other unpersisted activity do not reset it. The alert does **not** change the deletion deadline. Do **not** invent a rejection or closure decision solely to satisfy retention. Record cleanup in the deletion ledger/audit.

| Record class | Retention | Notes |
| ------------ | --------- | ----- |
| Closed, rejected, or unconverted Service Request | 12 months | Terminal `Rejected` and `Closed` follow this clock from the terminal transition |
| Converted Service Request attachment bytes | Delete within 90 days after transfer | |
| Minimal converted Service Request + history | Maximum 12 months after closure | No attachment bytes after the 90-day attachment clock |
| Verified withdrawal (not converted) | Active deletion within 30 days unless legal hold | §6 |

#### Shared infrastructure records

| Record class | Retention | Notes |
| ------------ | --------- | ----- |
| Orphan staged file | Active deletion by 24 hours from upload | Recovery copy expires within seven additional days |
| Sent outbox record | 30 days | |
| Dead-letter outbox record | 90 days | |
| Status history, idempotency key, fingerprint | Same lifetime as parent aggregate | No shorter idempotency window |
| Privacy/DSR audit without file contents | 24 months | |

### 8. Backup, restore, RPO/RTO, and deletion ledger (locked terminology)

- PostgreSQL **recoverable-history window**: **7 days**, matching the Azure Database for PostgreSQL flexible-server default backup retention window ([Backup and restore](https://learn.microsoft.com/en-us/azure/postgresql/backup-restore/concepts-backup-restore)). Extending beyond 7 days is a later owner decision because backup retention must not become hidden permanent retention of personal data.
- Blob **soft-delete recovery window**: **7 days** (§5). Versioning is disabled.
- **Backup/recovery retention** defines how far back a restore can be attempted. It is **not** RPO and **not** RTO.
- **RPO** defines tolerable data loss. **RTO** defines tolerable restoration time. Neither is automatically seven days. Do not describe RPO/RTO as merely being “beyond” the retention window.
- Exact RPO and RTO are **measured through staging restore exercises**, then become **owner-approved live production gates**. They are **not numerically locked** in Checkpoint 12A.
- No indefinite manual exports of submission personal data.
- Restored environments are isolated from production identities and public DNS.
- After any restore that can resurrect deleted personal data, the deletion ledger must be reapplied before normal reviewer or public-enablement access.
- Backup retention is not a hidden permanent-retention mechanism.

The restore exercise must measure and record: maximum recoverable data loss; PostgreSQL restore/provisioning duration; Blob recovery duration; application validation duration; DNS/application recovery duration where relevant; deletion-ledger reapplication; isolation verification; owner; evidence date; accepted RPO/RTO; and escalation/rollback procedure. Production submission switches remain blocked until those measured values receive owner approval.

### 9. Incidents (locked)

- Name two functional roles (not invented personal names): **Privacy Owner** and **Security Incident Owner**.
- Maintain an incident register and a tested runbook.
- DPO/legal determination is made when PDPL Article (11) or counsel requires it.
- Incident evidence is minimized. Never send affected files through ordinary incident email.
- Notify the Unit and Data Subjects when PDPL Article (20) or later counsel requires it (24-hour / 72-hour clocks are statutory where they apply).
- Exercise the runbook before launch and at least annually.

### 10. Cross-border transfers (locked gate)

Transfers of personal data outside Jordan require an explicit adequacy / safeguards / Data-Subject-consent / DPIA gate before the transfer, per PDPL Articles (14)–(15) and MODEE’s transfer FAQ. Azure region selection for PostgreSQL, Blob, ACS, Log Analytics, and backups is therefore a **live verification gate**: do not invent a region here. If the selected region is outside Jordan, production submission enablement stays off until the transfer gate is recorded. Transferring databases outside Jordan can also trigger the Article (11) DPO gate in §3.

Microsoft-managed encryption at rest ([Azure Storage encryption](https://learn.microsoft.com/en-us/azure/storage/common/storage-service-encryption)) does not by itself satisfy Article (15).

## Classification

| Item | Classification |
| ---- | -------------- |
| Consent copy, `/privacy` required contents, version format, retention table, malicious-byte absolute 30-day ceiling, withdrawal, DSR process, Blob versioning-disabled + 7-day soft delete, incident roles, transfer gate | Locked architecture requirement and non-waivable production prerequisite |
| First published `privacy-YYYY-MM-DD-vN` value meeting §2, DPO evidence when Art. 11 applies, Azure region / adequacy, owner-approved RPO/RTO | Live tenant/domain/provider verification gate |
| Maximum `PendingScan` age | Staging-finalized numerical tuning (**D-17**); auto-transition to `ScanFailed` is locked |
| `/privacy` page, consent capture, cleanup jobs, DSR case tooling, restore drills | Target but not yet implemented |
| `privacy_consent_at` / `privacy_policy_version` columns | Already implemented foundation |

## Consequences

- Public forms and `GET /api/v1/submission-settings` cannot be enabled without a published immutable privacy version that satisfies §2. A stub `/privacy` page is not sufficient.
- Phone and budget-range fields remain omitted at launch (**D-17**); they are not additional personal data in the launch contract.
- Cleanup and orphan-reconciliation workers must implement the clocks above; exact poll intervals are **D-17** staging-finalized numbers.
- Internal deletion remains prohibited as an ordinary reviewer action (**D-18**).
- Non-terminal Career and Service Request records cannot remain indefinitely.

## Related

- [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §4–§5, §8.4, §12, §14–§15
- [`SECURITY_RULES.md`](../SECURITY_RULES.md)
- [`OPERATIONS_AND_TESTING.md`](../OPERATIONS_AND_TESTING.md) §12.3, §12.5
- [`D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`](D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md)
- [`D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](D-18-INTERNAL-WORKFLOW-PERMISSIONS.md)
