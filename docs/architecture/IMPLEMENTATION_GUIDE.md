---
title: "Implementation Guide"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API only"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# Implementation Guide

Delivery epics, four-person ownership lanes, ClickUp task requirements, and the production-enablement checklist.

> **Scope:** Independent Internal Backend delivery against the Website API contract. Website-owned management and submission proxy slices (WP3–WP7) are implemented and tested; Chat/WP8–WP9, live provider integrations, and production identity remain separate gates. Authoritative submission requirements: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).

## 14. Implementation Sequence & Ownership

### 14.1 Delivery epics

| **Epic**                                        | **Deliverables**                                                                                                                                                                                                                                                                                                                                                                                                        | **Exit gate**                                                                                                                       |
| ----------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------- |
| 0\. Foundation                                  | Monorepo conventions, Next.js/API skeletons, Docker, CI, OpenAPI, ProblemDetails, architecture tests                                                                                                                                                                                                                                                                                                                    | Both apps build; quality gate passes                                                                                                |
| 1\. Data                                        | Entities/configurations, public-read tables, migrations, seed data, private data resources                                                                                                                                                                                                                                                                                                                              | Fresh DB migrates and seeds                                                                                                         |
| 2\. Public reads                                | Company, departments, services, portfolio, careers public-read endpoints; frontend routes integrate incrementally                                                                                                                                                                                                                                                                                                       | Backend public-read contracts green; frontend routes may follow in a later integration slice                                        |
| 3\. Service identity                            | Incremental Service slug migration + public contract exposure (**D-14**) — **backend slice done**                                                                                                                                                                                                                                                                                                                       | Slug uniqueness confirmed; services selectable by slug                                                                              |
| 4\. Internal inbox minimum                      | Typed Website-backed careers/service-request inboxes, authorized CEO transitions, actor identity, clean-only mediation, and audit (**D-13**, **D-16**, **D-18**)                                                                                                                                                                                                                                                                  | Implemented contract; staging/provider/identity evidence required before public enablement                                                                                       |
| 5\. Service requests                            | Submissions acceptance slice: Turnstile, rate limit, idempotency, attachments, transaction, confirmation (**WP13 backend implemented**; production switch remains false). Phone and budget omitted at launch. Frontend form remains later.                                                                                                                                                                              | Valid/invalid/concurrent tests pass; switch remains off until gates clear                                                           |
| 6\. Careers applications                        | Application POST, streaming upload, Blob quarantine staging, compensation (**WP13 backend implemented**; production switch remains false). Scan-result promotion and frontend form remain later. Phone omitted at launch.                                                                                                                                                                                               | Safe staging application succeeds; switch remains off until gates clear                                                             |
| 7\. Notifications                               | Outbox worker, ACS Email adapter, templates, retry/dead letter                                                                                                                                                                                                                                                                                                                                                          | Provider outage drill passes                                                                                                        |
| 8\. Frontend integration                        | Wire `/careers`, `/careers/[slug]/apply`, `/start-project`; preserve UI; honest empty states                                                                                                                                                                                                                                                                                                                            | Accessibility and E2E green                                                                                                         |
| 8a\. Redesigned content sync (**D-20**, WP14C+) | **WP14D implemented** PostgreSQL schema, Migration A empty new roots, Migration B legacy preflight + seven-root baseline, immutable revisions, slug mapping, catalog order IT→Marketing→Events, typed Home blocks + locked CTA, email+Instagram. **WP14E implemented** published-pointer public reads, D-20 cache headers, and frontend source-of-truth cutover. **Deferred:** content-management HTTP, internal CMS UI | Gates in [`docs/redesigned-content-source-of-truth/TEST_AND_ROLLOUT.md`](../redesigned-content-source-of-truth/TEST_AND_ROLLOUT.md) |
| 9\. Hardening                                   | Headers, privacy/log review, telemetry, alerts, SEO, accessibility, performance                                                                                                                                                                                                                                                                                                                                         | No release blocker remains                                                                                                          |
| 10\. Release                                    | Staging acceptance, backup/restore, migration/recovery rehearsal, production smoke                                                                                                                                                                                                                                                                                                                                      | Management/product acceptance                                                                                                       |

**WP13 correction batch (D-19).** The public Website owns the bounded intake boundary and quarantine state. This Internal Backend consumes only the protected Website inbox/workflow contract and does not implement a second submission aggregate, storage path, or parser. Historical **D-01**–**D-11** statuses are untouched and **D-15**–**D-18** remain authoritative.

Current backend evidence includes typed Website clients for content, careers, services, and submissions; workload authentication and actor propagation; preserved Internal facade routes; Clean-only submission filtering and mediated downloads; CEO-only transitions with Website-owned validation, versioning, idempotency, and audit; contract/functional/architecture tests; and documentation/worklog updates. Website persistence, scan/email workers, Entra values, and production submission enablement remain external gates and are not copied or reimplemented here.

### 14.2 Four-person IT responsibility lanes

| **Lane**                         | **Primary responsibility**                                               | **Required collaboration**                    |
| -------------------------------- | ------------------------------------------------------------------------ | --------------------------------------------- |
| Backend owner / Head of IT       | Architecture, business rules, contracts, integration, sign-off           | Pairs on security-sensitive backend changes   |
| Backend/data contributor         | EF mappings, PostgreSQL, migrations, seed scripts, integration tests     | Reviews API/data consistency                  |
| Frontend/integration contributor | Next.js routes, design system, forms, accessibility, E2E                 | Coordinates DTO and error contract            |
| Platform/QA contributor          | Docker, Actions, Azure, networking, storage/security, monitoring, drills | Coordinates environments and release evidence |

> **PEER-REVIEW RULE:** No contributor approves their own security-sensitive change. Upload handling, migrations, secrets, production networking, content data scripts, and release automation require at least one peer reviewer.

### 14.3 ClickUp task contract

- User outcome and linked requirement/section IDs.

- Feature module, frontend route, endpoint/DTO, and database impact.

- Success, validation, abuse/security, empty, and error acceptance examples.

- Required automated/manual evidence and observability changes.

- Dependencies, migration/rollout/recovery notes, responsible owner, and reviewer.

## 15. Production Enablement

### 15.2 Production enablement checklist

- Satisfy every applicable non-waivable prerequisite in [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §14. Residual-risk waivers are not permitted.

- Resolve remaining classified gates in submission requirements §15 (live verification, staging-finalized numbers, deferred features) before the work they block. Do not reopen **D-15**–**D-18** architecture.

- Confirm **D-12**, **D-13**, **D-14**, **D-15**, **D-16**, **D-17**, and **D-18** remain aligned with implementation.

- Approve final copy, contact channels, three departments, services (with reviewed per-department slugs), and any **real** opportunity content when supplied. Portfolio media/alt text and Portfolio UI are **not** initial WP14 production gates (**D-20**); backend Portfolio may remain empty.

- Publish `/privacy` with an immutable `privacy-YYYY-MM-DD-vN` version whose contents satisfy **D-15** §2. Publishing any page is not sufficient. Confirm CV/attachment policy, retention/deletion including recovery-copy window, DSR, DPO evidence when Article 11 applies, incident runbooks, and owner-approved RPO/RTO.

- Verify DNS, TLS, ACS sender authentication, private endpoints/DNS, managed identity, Key Vault, database permissions, Blob public-access/Shared Key settings, Blob versioning **disabled**, 7-day soft delete, Defender scanning, Turnstile widgets, and recorded cost/suitability approval.

- Prove the implemented Website-backed inbox capabilities—including transitions, mapped Department tuples, `expectedVersion` concurrency, actor-audit fields, Clean-only access, and audit—in staging before enabling either public submission switch. Website migration application and provider/identity evidence remain release gates.

- Complete release-blocking tests and staging drills; capture evidence in ClickUp. Do not invent company domain, tenant, group IDs, region, prices, or numeric thresholds in documentation.
