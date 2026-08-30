---
title: "Feature Flows"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# Feature Flows

Published-content navigation, service-request intake, career application and CV handling, notification delivery, content updates, and edge cases.

> **Scope:** Public website and public ASP.NET Core API feature flows. **WP13** implements submission acceptance backend flows with fail-closed production enablement. Scan-result processing, receipt/email workers, and internal inbox remain deferred. Authoritative submission rules: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md). Turnstile and Blob quarantine staging are implemented (**D-16**, **D-17**). Phone, budget, and assignment are omitted/unreachable at launch.

## 10. Feature Workflows

### 10.1 Published content and navigation

```mermaid
flowchart TB
    A["1. Load route"] --> B["2. Read published content"]
    B --> C["3. Cache safely"]
    C --> D["4. Render semantic HTML"]
    D --> E["5. Navigate or follow CTA"]
    B -->|Hidden or stale| X["404 or intentional empty state"]
```

### 10.2 Service request with attachments (**WP13 backend implemented**)

Normative detail: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §4–§7.

```mermaid
flowchart TB
    A["1. Validate method, envelope, Idempotency-Key, X-ASQ-Turnstile-Token"] --> B["2. Acquire rate/concurrency permits"]
    B --> C["3. Siteverify hostname/action/age"]
    C --> D["4. Optional idempotency peek; fingerprint not yet known"]
    D --> E["5. Stream bounded multipart; any part order"]
    E --> F["6. Normalize departmentSlug and optional serviceSlug"]
    F --> G["7. Department/optional-Service reads; reject mismatch"]
    G --> H["8. File rules, fingerprint, replay/conflict"]
    H --> I["9. Stage attachments in quarantine if any"]
    I --> J["10. Commit request, metadata, history, outbox"]
    J --> K["11. Return 201 Created"]
    K --> L["12. Process scan results later"]
    A -->|Invalid headers or envelope| X["Safe ProblemDetails"]
    C -->|Siteverify fail| X
    G -->|Unpublished or mismatched| Z["409 safe conflict; no Blob/DB write"]
    I -->|Partial failure| Y["Compensate or orphan-reconcile staged objects"]
```

Public route: `POST /api/v1/service-requests` (**WP13**). Department required. Service optional via per-department Service slug (**D-14**); department-only requests persist `ServiceId = NULL`. Phone and budget range omitted at launch (**D-17**). Required headers: `Idempotency-Key` and `X-ASQ-Turnstile-Token` ([`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §8.1). Rate/concurrency acquisition happens after header/envelope syntax validation and before Siteverify. Department/Service slug fields are in the multipart body, so selection reads occur after streaming and still before Blob staging or database writes. Siteverify precedes any multipart body consumption. Zero-attachment requests never call Blob. Attachment acceptance means quarantine plus `PendingScan` only, never a structural-safety claim (**D-19**). Scan-result promotion to `submission-clean` remains deferred (**D-16**). No storage key may be committed without the corresponding durable private object. Production enablement remains false; adapters do not mean providers are live.

Zero-attachment service requests skip scan and are created directly `Clean` + `Submitted` with both receipt and staff outbox events permitted in the acceptance transaction.

### 10.3 Career application and CV (**WP13 backend implemented**)

Deferred scan-result processing under Submissions. Canonical route: `POST /api/v1/career-opportunities/{slug}/applications`.

```mermaid
flowchart TB
    A["1. Validate method, envelope, Idempotency-Key, X-ASQ-Turnstile-Token"] --> B["2. Acquire rate/concurrency permits"]
    B --> C["3. Siteverify hostname/action/age"]
    C --> D["4. Opportunity and idempotency reads"]
    D --> E["5. Stream bounded multipart sections"]
    E --> F["6. Normalize, fingerprint, file rules"]
    F --> G["7. Stage accepted CV in quarantine"]
    G --> H["8. Commit application, CV metadata, PendingScan, fingerprint, reference, receipt outbox"]
    H --> I["9. Return 201 Created"]
    I --> J["10. Process scan results later"]
    D -->|Closed or stale| X["409; stop before body/Blob/DB write"]
    C -->|Siteverify fail| Y["Reject; no body, Blob, or database write"]
    G -->|Unsafe or partial| Z["Reject; compensate staged objects if any"]
```

`PendingScan` means only that the bytes are in private quarantine and no security authority has ruled yet. It is not a structural-safety, encryption, or malware claim: PDF intake performs only the minimal bounded envelope checks in **D-19**, and Clean later requires both Defender approval and the isolated post-upload structural/policy validator. An envelope-valid encrypted PDF is accepted into `PendingScan` with no safety claim.

`Received` is request-processing only, not a durable DB status. Required headers: `Idempotency-Key` and `X-ASQ-Turnstile-Token` ([`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §8.1). Siteverify precedes any multipart body consumption and any Blob operation or database write. Because the opportunity slug is in the URL, selection reads occur after Siteverify and before the body. Rate/concurrency acquisition happens after header/envelope syntax validation and before Siteverify. Submitter receipt may send while scanning is pending. Staff notification only after submission-level Clean and business `Submitted`. Phone omitted at launch (**D-17**). Production enablement remains false.

### 10.3.1 Careers public-read browse

When `GET /api/v1/career-opportunities` returns zero items, `/careers` renders the designed empty state **immediately**. Eleven placeholder careers are **removed** (**WP14E** / **D-20**) and do not remain until real roles exist. `/careers/apply` permanently redirects to `/careers` and never renders or accepts a general application. Career detail pages (`/careers/{slug}`) remain skipped. `/careers/{slug}/apply` is offered only for real published/open opportunities.

1. Client requests `GET /api/v1/career-opportunities` and/or `GET /api/v1/career-opportunities/{slug}`.
2. API evaluates visibility with one captured UTC instant against Open status, published schedule, deadline, and published parent Department.
3. Successful responses return only approved public fields with normative `Cache-Control: public, max-age=0, s-maxage=30, must-revalidate` (**D-20**). Frontend authoritative reads use `cache: "no-store"`.
4. Hidden or unknown detail states return the same safe `404 ASQ-NOT-FOUND`.

### 10.4 Notification delivery (target; not implemented)

```mermaid
flowchart TB
    A["1. Durable acceptance queues receipt outbox"] --> B["2. Worker claims due batch"]
    B --> C["3. Send minimal receipt template"]
    C --> D["4. Mark sent or schedule retry"]
    D --> E["5. Alert on dead letters or repeated failure"]
    F["Clean + Submitted transaction"] --> G["Queue staff-review outbox"]
    G --> B
    C -->|Transient provider failure| B
```

Receipt email may precede Clean. Staff-review email only after Clean/`Submitted`. No attachments or private storage URLs.

### 10.5 Content update during the public-only phase

> **D-20 supersession for redesigned content.** **WP14D implemented** the guarded one-time baseline Migration A/B in PostgreSQL. **WP14E implemented** published-pointer public reads and frontend cutover. Mutable business content will later be edited through the authenticated internal system using immutable revisions and draft/published pointers — not ad-hoc seed scripts. Migration A leaves new root tables empty; Migration B runs legacy preflight, inserts seven new stable roots (manifest UUIDs), then revisions and typed `SystemBaseline` publication events. Ongoing edits must not use indefinite EF `HasData` updates. The historical public-only seed workflow below remains for pre-internal-CMS operations only.

1.  An authorized IT contributor prepares a reviewed seed/data change; no public or hidden admin route exists.

2.  A peer verifies content, publication flags, slugs, media keys, accessibility text, and link safety.

3.  CI validates the data script/migration against a clean database and staging copy.

4.  The approved production change is applied through the controlled deployment process.

5.  The public API cache expires or is invalidated, then the Next.js route revalidates and displays the change.

### 10.6 Edge cases

| **Case**                                                                        | **Required result**                                                                                                                                                                 |
| ------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Service unpublished after page load                                             | 409 stale selection; retain safe form values and refresh choices                                                                                                                    |
| Department/service mismatch                                                     | 409 safe conflict; composite FK also prevents inconsistent rows                                                                                                                     |
| Opportunity closes after page load                                              | 409 closed; no durable application/file record                                                                                                                                      |
| Same Idempotency-Key and fingerprint                                            | Return original stored 201 representation; no duplicate rows/emails                                                                                                                 |
| Same key, different fingerprint                                                 | 409 `ASQ-IDEMPOTENCY-CONFLICT`                                                                                                                                                      |
| Concurrent same key                                                             | Serialized by DB uniqueness; loser waits then compares fingerprint                                                                                                                  |
| Blob succeeds, database fails                                                   | Compensating delete/quarantine; no false confirmation                                                                                                                               |
| Process crashes after orphan upload                                             | Scheduled cleanup identifies unreferenced staged objects                                                                                                                            |
| Email provider unavailable                                                      | Submission remains accepted; outbox retries and alerts                                                                                                                              |
| No portfolio/opportunities                                                      | Intentional accessible empty state; Portfolio/Careers list APIs return empty pages with zero totals when no published items exist                                                   |
| Public submissions before inbox                                                 | Remain disabled until minimum internal inbox (transitions, mapped Department tuples, actor identity, `expectedVersion`, audit) and non-waivable gates exist (**D-13**, **D-18**)    |
| Career Application still non-terminal 30 calendar days after `submittedAt`      | Alert `CareerDecisionManager`; do not change status or reset the 12-month deletion clock (**D-15**)                                                                                 |
| Service Request 30 calendar days without a persisted business-status transition | Alert `ServiceRequestDecisionManager`; first period from `submittedAt`; persisted status transition resets only this inactivity-alert clock; deletion deadline unchanged (**D-15**) |

### 10.7 Frontend integration target (later; not this checkpoint)

Routes: `/careers`, `/careers/[slug]/apply`, `/start-project`. Details: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §13. Preserve approved UI; `/careers/apply` permanently redirects to `/careers`; remove general-application and `mailto:` apply flows when wiring live APIs; do not transfer fake Careers/Portfolio mocks into PostgreSQL. No `/careers/[slug]` detail route.
