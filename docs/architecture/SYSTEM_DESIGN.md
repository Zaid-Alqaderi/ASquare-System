---
title: "A Square Public Website - System Design"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API only"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# A Square Public Website - System Design

System purpose, requirements, trust boundaries, technology baseline, deployment model, decisions, and references.

> **Scope:** Public website and public ASP.NET Core API plus the separate Internal API integration boundary. The private operations portal UI remains a separate target product; the Website protected inbox/workflow contract and Internal proxy are implemented.

## 1. Purpose, Scope & Decisions

### 1.1 Purpose

This document is the single technical reference for implementing A Square's first public website. It consolidates the approved requirements, database model, public/private separation, backend blueprint, and public feature set into one coherent design that frontend, backend, QA, platform, and management can review.

### 1.2 Product goals

1.  Explain who A Square is, its story, mission, vision, values, and three departments.

2.  Help prospective clients discover appropriate services and credible portfolio work.

3.  Convert qualified visitors into traceable service requests.

4.  Publish real freelance opportunities and accept secure, opportunity-specific applications.

5.  Provide a maintainable, secure foundation that the four-person IT team can operate and extend.

### 1.3 Scope boundary

| **Included in the public system (current + approved target)**                                                                               | **Excluded from the public system**                                                             |
| ------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------- |
| Public Next.js website and public ASP.NET Core API                                                                                          | Employee sign-in, Identity tables, RBAC, and reviewer endpoints on the public deployment (D-03) |
| Published content reads (implemented) and anonymous submissions (**WP13** backend implemented; production enablement switches remain false) | Public résumé/CV access or applicant/submission lookup                                          |
| Service requests and opportunity-bound application capture (**WP13** backend implemented; fail-closed)                                      | ClickUp as source of truth or automatic task creation at launch                                 |
| Private file intake and scan tracking (quarantine staging implemented; scan-result processing **target**)                                   | Arabic/localization tables and language switching                                               |
| Outbox email confirmations and team notifications (acceptance outbox rows implemented; workers **target**)                                  | AI chatbot/RAG, payments, booking, live chat, customer accounts                                 |
| English-only content                                                                                                                        | Full CMS/operations product beyond the minimum internal submission inbox                        |

| **Separate internal product (portal UI target)**                      | **Notes**                                                                                |
| -------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| Authenticated internal portal + Internal API for submission review   | Internal API proxy is implemented; portal UI and live identity evidence remain gated (**D-13**) |
| Careers/service-request inboxes, clean-file download, status history | Website contract and Internal proxy implemented; Clean/provider gates remain               |
| Employee authentication and reviewer roles                           | Selected Entra product in **D-16**; live tenant evidence gated; launch roles in **D-18** |

Authoritative submission field/route/lifecycle rules: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).

### 1.4 Locked decisions

- Separate deployments: public web and public API are not routes inside the future private portal.

- Anonymous browsing and form submission: no public user accounts or authentication tables.

- Career applications must reference a real opportunity that is open at server time; no general application path.

- PostgreSQL is the source of truth; email is notification-only.

- Public content is database-backed. Until a separate operations system exists, reviewed seed/data scripts are the write mechanism.

- The backend is a feature-based modular monolith using ASP.NET Core; the frontend uses React/Next.js; PostgreSQL, Docker, GitHub Actions, Azure, and the existing domain/email assets remain the platform direction.

## 2. Requirements & Quality Attributes

### 2.1 Public information architecture

> **Historical v1.0 baseline (superseded for current public routes).** The table below reflects the original Word-document snapshot. The **approved redesigned public IA** is locked in **D-20** and [`docs/redesigned-content-source-of-truth/`](../redesigned-content-source-of-truth/README.md). Do not recreate merged or removed routes (`/about`, `/services`, live `/portfolio`, general `/careers/apply`, `/careers/[slug]` detail) when implementing the current site. The Opportunity row below is historical only.

| **Area**          | **Route**                  | **Required experience**                                                      |
| ----------------- | -------------------------- | ---------------------------------------------------------------------------- |
| Home              | /                          | Value proposition, department/service/project previews, process, primary CTA |
| About             | /about                     | Story, definition, mission, vision, and approved values                      |
| Departments       | /departments               | Three accessible cards: IT Solutions, Event Coordination, Marketing          |
| Department detail | /departments/\[slug\]      | Department description, services, portfolio, contextual CTA                  |
| Services          | /services                  | Browse/filter published services; details presented in-page                  |
| Portfolio         | /portfolio                 | Published work, media, summaries, department filter, optional external URL   |
| Careers           | /careers                   | Open opportunities and intentional empty state                               |
| Opportunity       | /careers/\[slug\]          | Complete role information, skills, deadline, apply CTA                       |
| Apply             | /careers/\[slug\]/apply    | Opportunity-bound application and résumé upload                              |
| Contact           | /contact                   | Published channels and general contact guidance                              |
| Start a Project   | /start-project             | Structured service request; may preselect department/service                 |
| Legal             | /privacy and /terms        | Privacy notice, consent context, and basic terms                             |
| System states     | not-found and error routes | Branded 404, loading, empty, success, and safe error experiences             |

#### 2.1.1 Approved redesigned public IA (D-20)

| **Area**              | **Route**                                                                  | **Required experience**                                                                                                                   |
| --------------------- | -------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- |
| Home                  | `/`                                                                        | Approved redesign; absorbs former `/about` content                                                                                        |
| Departments           | `/departments`                                                             | Three departments; services in-page                                                                                                       |
| Department detail     | `/departments/it`, `/departments/marketing`, `/departments/event-planning` | Frontend route keys; backend canonical slugs mapped (**D-20**)                                                                            |
| Careers               | `/careers`                                                                 | Intentional empty state when no open opportunities                                                                                        |
| Apply                 | `/careers/{slug}/apply`                                                    | Opportunity-bound only; no general application                                                                                            |
| Contact               | `/contact`                                                                 | Intent routing; email `contact@a-square.org` + Instagram `https://www.instagram.com/asquare.jo/`; **no location**; LinkedIn deferred      |
| Start a Project       | `/start-project` (+ preselected variants)                                  | Non-production until submission gates close                                                                                               |
| Documentation         | `/documentation`                                                           | Developer resource                                                                                                                        |
| Privacy               | `/privacy`                                                                 | Canonical privacy route; initially static/version-controlled frontend (**D-20**); backend versioned legal publishing deferred to **D-15** |
| Terms                 | `/terms-and-conditions`                                                    | Initially static/version-controlled frontend (**D-20**); backend versioned legal publishing deferred to **D-15**                          |
| Legacy privacy URL    | `/policies-and-terms`                                                      | Redirect to `/privacy`                                                                                                                    |
| General careers apply | `/careers/apply`                                                           | Permanent redirect to `/careers` (**D-20**)                                                                                               |

Recovery tag for hardcoded UI baseline (reference / parity / pre-cutover only — **not** post-cutover production fallback): `baseline/redesigned-hardcoded-ui` → `66a7ad1`.

Departments publish in locked order **IT → Marketing → Events**. Content CMS uses immutable revisions with draft/published pointers; roles are Entra-administered outside the content app (**D-20**).

### 2.2 Primary audiences and outcomes

| **Audience**       | **Need**                                             | **Successful outcome**                                            |
| ------------------ | ---------------------------------------------------- | ----------------------------------------------------------------- |
| Prospective client | Understand capabilities and credibility              | Find a service and submit a traceable request                     |
| Potential partner  | Assess company and department fit                    | Review work and contact A Square                                  |
| Freelancer         | Find a relevant current opportunity                  | Submit one valid application with résumé                          |
| A Square team      | Receive reliable intake and publish approved content | Use database records and notifications without relying on inboxes |

### 2.3 Quality attributes

| **Attribute**   | **Design target**                                          | **Primary mechanism**                                                |
| --------------- | ---------------------------------------------------------- | -------------------------------------------------------------------- |
| Security        | No unauthorized access to PII or submission-file bytes     | Private data plane, least privilege, validation, scanning, safe logs |
| Accessibility   | WCAG 2.2 AA target                                         | Semantic HTML, keyboard flow, labels, focus, contrast, announcements |
| Performance     | Fast first render and responsive forms                     | Server rendering, image optimization, caching, bounded payloads      |
| SEO             | Every indexable route discoverable and correctly described | Metadata API, canonical URLs, sitemap, robots, structured hierarchy  |
| Reliability     | Accepted submission survives email/provider failure        | PostgreSQL transaction + outbox + retries                            |
| Maintainability | Four contributors can work without cross-feature coupling  | Modules, dependency rules, contracts, tests, ownership               |
| Privacy         | Collect and retain only approved personal data             | Consent evidence, no public lookup, retention/deletion runbook       |
| Observability   | Failures are diagnosable without exposing PII              | Trace IDs, structured events, metrics, health checks, alerts         |

## 3. System Context & Trust Boundaries

```mermaid
flowchart TB
    V["Public visitor"] -->|HTTPS| W["Next.js public web"]
    W -->|JSON or multipart| A["ASP.NET Core public API"]
    subgraph B["A Square public-system boundary"]
        W
        A
        A -->|SQL over TLS| P[("PostgreSQL")]
        A -->|SDK over HTTPS| S["Azure Blob Storage"]
        A -->|Adapters| E["Email, bot, Key Vault, and Monitor"]
    end
    subgraph O["Outside the current design"]
        F["Future private operations system"]
    end
```

The public website and API are separate from the independent private operations
system. The Website-side protected integration contract and Internal proxy
implement the minimum submission inbox slice; the portal UI and live identity
configuration remain deployment gates.

### 3.1 Actors and systems

| **Element**                | **Trust level**                     | **Responsibility**                                                                                                                                                                                                                                                   |
| -------------------------- | ----------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Public visitor/browser     | Untrusted                           | Browse approved content and submit bounded anonymous forms                                                                                                                                                                                                           |
| Next.js public web         | Public compute                      | Render routes, collect input, manage client UX and API calls                                                                                                                                                                                                         |
| ASP.NET Core public API    | Public compute / policy enforcement | Authorize the permitted anonymous surface through validation, rules, persistence, and safe responses                                                                                                                                                                 |
| PostgreSQL                 | Private data plane                  | Authoritative public content; later submissions, file metadata, and outbox state                                                                                                                                                                                     |
| Azure Blob Storage         | Mixed containers                    | Locked storage technology. Public portfolio delivery (later) and private `submission-quarantine` / `submission-clean` (**D-16**; account **target but not yet implemented**)                                                                                         |
| Email/bot providers        | External dependency                 | Selected products: ACS Email and Cloudflare Turnstile (**D-16**, **D-17**). Adapter pattern remains; products are not an open choice. **WP13** implements the Turnstile Siteverify adapter fail-closed; ACS Email workers remain **target but not yet implemented**. |
| Internal submission system | Private separate product (target)   | Entra-authenticated review inbox, clean-file download, **D-18** transitions and audit; see [`INTERNAL_SUBMISSION_SYSTEM.md`](INTERNAL_SUBMISSION_SYSTEM.md)                                                                                                          |

### 3.2 Trust-boundary rules

- Nothing from the browser is trusted, including IDs, MIME types, filenames, timestamps, bot claims, and hidden form fields.

- The public API is the only public component allowed to write submission data or submission-file metadata.

- PostgreSQL, private staged/quarantine submission-file storage, and Key Vault are not directly internet-addressable.

- The frontend cannot authorize a record; publication and opportunity availability are re-evaluated by the API.

- Knowing an internal system address must never grant access, but no internal address or link is exposed in this public product.

Target private object storage holds Career CV bytes and Service Request attachment bytes. PostgreSQL stores submission-file metadata only. Reviewer access is Clean-gated through the separate internal system.

## 4. Technology & Deployment Architecture

### 4.1 Technology baseline

| **Layer**       | **Decision**                           | **Implementation rule**                                                                                                                                            |
| --------------- | -------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Frontend        | React + stable Next.js App Router      | Pin the selected stable version in the lockfile; prefer Server Components and route metadata                                                                       |
| Backend         | .NET 10 LTS / ASP.NET Core 10          | Controller-based REST under /api/v1; remain current on supported patches                                                                                           |
| Data            | EF Core 10 + Npgsql 10 + PostgreSQL 18 | One composed DbContext and one reviewed migration stream                                                                                                           |
| Storage         | Azure Blob Storage                     | Locked technology. Separate public-media containers from private `submission-quarantine` / `submission-clean` (**D-16**). Defender for Storage on-upload scanning. |
| Hosting         | Azure App Service on Linux             | Two independent apps may share one plan at launch; separate builds and configuration                                                                               |
| Containers      | Docker                                 | Non-root runtime where supported, minimal images, no embedded secrets                                                                                              |
| Reverse proxy   | Nginx, conditional                     | Use only as a thin proxy in front of self-hosted Next.js when required; Azure remains the TLS/edge boundary                                                        |
| Delivery        | GitHub + GitHub Actions                | Build, test, scan, create migration artifact, deploy with environment approval                                                                                     |
| Observability   | OpenTelemetry + Azure Monitor          | Correlate frontend/API/dependency failures without PII attributes                                                                                                  |
| Work management | ClickUp                                | Track implementation tasks; never store authoritative submissions or submission files                                                                              |

### 4.2 Production topology

```mermaid
flowchart TB
    U["Public browser"] --> D["DNS and TLS"]
    D --> W["Next.js web app"]
    W --> A["ASP.NET Core API app"]
    subgraph Z["Azure private data plane"]
        A --> P[("PostgreSQL Flexible Server")]
        A --> B["Blob Storage and malware scanning"]
        A --> K["Key Vault, Monitor, email, and alerts"]
    end
    G["GitHub Actions"] -->|Build, test, scan, deploy| W
    G -->|Reviewed migration artifact| A
```

### 4.3 Environment strategy

| **Environment** | **Purpose**                | **Data and access rule**                                                                       |
| --------------- | -------------------------- | ---------------------------------------------------------------------------------------------- |
| Local           | Feature development        | Docker Compose; synthetic data; local storage/email adapters; no production secrets            |
| CI              | Automated verification     | Ephemeral PostgreSQL; deterministic build/test; dependency and image scan                      |
| Staging         | Production-like acceptance | Separate configuration/resources; test files and mail sink/approved test recipients            |
| Production      | Live public site           | Private data plane, managed identity, approved senders, monitoring, backup, and change control |

> **COST-BASELINE NOTE:** The current B1 budget does not include deployment slots or a dedicated edge/WAF service. The design therefore requires a reviewed migration artifact, staging rehearsal, and a documented rollback/forward-fix procedure rather than assuming blue-green slots.

## 15. Decision Register & References

### 15.1 Decision register

<!-- prettier-ignore -->
| **ID** | **Decision**                                                                            | **Status**                                        |
| ------ | --------------------------------------------------------------------------------------- | ------------------------------------------------- |
| D-01   | English-only public launch; no translation tables                                       | Locked                                            |
| D-02   | Separate public web/API and future private operations deployments                       | Locked                                            |
| D-03   | No public accounts, employee auth, RBAC, admin/reviewer endpoints, or submission lookup | Locked                                            |
| D-04   | Next.js App Router + ASP.NET Core 10 modular monolith + PostgreSQL 18                   | Technical baseline                                |
| D-05   | 11 domain tables + notification_outbox infrastructure table                             | Technical baseline                                |
| D-06   | Request fingerprint and résumé scan fields added to enforce approved workflows          | Technical correction in this design               |
| D-07   | Controlled seed/data scripts until separate operations system exists                    | Locked for public-only phase                      |
| D-08   | Email provider behind adapter; ACS budgeted, GoDaddy SMTP conditional                   | Provider test/approval required                   |
| D-09   | PDF/DOCX, 5 MiB and rate/cache defaults                                                 | IT/management approval and telemetry tuning       |
| D-10   | Retention, privacy wording, deletion, incident and backup policy                        | Management/privacy approval required              |
| D-11   | Nginx retained only where self-hosted Next.js proxy behavior is needed                  | Deployment decision before container finalization |
| D-12   | Submissions module owns CareerApplication and ServiceRequest aggregates; approved Infrastructure edges to Careers.Domain and Departments.Domain only                      | Locked target architecture — Website foundation, protected inbox/workflow contract, and Internal proxy implemented; workers/providers remain gated        |
| D-13   | Separate internal portal/API Host for submission review; public enablement gated on minimum inbox and non-waivable controls                                               | Locked target architecture — identity product selected in D-16; live tenant evidence gated; control non-waivable                                                      |
| D-14   | Add stable public Service slugs via incremental migration; uniqueness scoped per Department; composite service/department FK                                              | Locked target architecture — Service slug column, seed, DTOs, alternate key, and composite FK implemented; WP13 Service Request acceptance is implemented fail-closed |
| D-15   | Privacy consent copy/version, retention, DSR, incident/backup, cross-border transfer gate                                                                                 | Locked architecture — tooling unimplemented; first published privacy version is a live gate                                                                           |
| D-16   | Blob topology, Defender for Storage, ACS Email, Entra P1/Business Premium, internal network shape                                                                         | Locked architecture — selected providers; WP13 quarantine adapter implemented fail-closed; live Azure/scanner/email/Entra evidence gated                              |
| D-17   | Turnstile, rate-limit/multipart control types, timeout classes; phone and budget omitted at launch                                                                        | Locked architecture — numbers staging-finalized; WP13 implements public-acceptance adapters fail-closed; providers are not live                                       |
| D-18   | Launch internal roles, transition matrix, inbox/audit; assignment/reopen/correction/portal deletion deferred                                                              | Locked architecture — implementation not started                                                                                                                      |
| D-19   | WP13 PDF intake boundary: minimal bounded envelope only; custom structural parser removed; Clean requires Defender plus isolated post-upload structural/policy validation | Locked architecture — additive WP13 correction; intake implemented; isolated validator not implemented                                                                |
| D-20   | Redesigned content source of truth: PostgreSQL runtime, Migration A/B (seven new roots + legacy preflight), immutable revisions, Entra role assignment, dynamic fetch/cache, typed Home blocks       | Locked architecture — WP14C documentation; persistence/schema/baseline implemented in WP14D; public-read APIs and frontend source-of-truth cutover implemented in WP14E; internal content-management remaining                                                                                                    |

#### Additive clarifications (do not rewrite historical D-01–D-11 wording above)

- **D-03** continues to apply to the **public** deployment. Employee auth and reviewer tools belong only to the separate internal system (**D-13**). Launch application roles are **D-18**.
- **D-05** recorded the original v1.0 logical public-system target of eleven domain tables plus the notification outbox. It was **not** a statement of the current public-read physical PostgreSQL schema. That original logical target already included submission-related concepts such as Service Requests, Career Applications, and résumé files. **D-12** supersedes and expands the submission portion of that logical target without retroactively altering the historical D-05 row. The authoritative current physical schema remains the actual EF Core migration history and model snapshot. Submission foundation tables and the protected Website inbox/workflow contract exist via additive migrations. **WP13** implements public acceptance endpoints fail-closed; scan-result workers, portal UI, and production identity remain gated. Treat [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) and [`DATA_MODEL.md`](DATA_MODEL.md) as authoritative for that expansion.
- **D-08** historical status remains “Provider test/approval required”. Checkpoint 12A **D-16** is the additive production selection: Azure Communication Services Email with Microsoft Entra/managed-identity authentication. GoDaddy/Microsoft 365 may remain the human-mailbox and DNS platform. GoDaddy mailbox SMTP/Basic Auth is not the production automation path.
- **D-09** provisional `5 MiB` résumé figure is superseded for the submission **target** by locked decimal constants `10,000,000` / `20,000,000` / `50,000,000` bytes in [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md). D-09 rate/cache defaults remain **D-17** staging-finalized numerical tuning. Historical D-09 status is unchanged.
- **D-10** historical status remains “Management/privacy approval required”. Checkpoint 12A **D-15** records the locked consent copy, `/privacy` publication contents, versioning scheme, retention table (including non-terminal clocks, withdrawal, and the absolute 30-day malicious-byte ceiling that legal hold cannot extend), 30-day Career/Service inactivity alerts that do not reset deletion clocks, DSR process, Blob versioning-disabled + 7-day soft delete, incident/backup windows, and cross-border transfer gate. The first published privacy-policy version that satisfies D-15 §2, DPO evidence when Article 11 applies, owner-approved RPO/RTO, and Azure-region adequacy remain live verification gates.
- **D-11** historical status is unchanged.
- Azure Blob Storage in §4.1 is the locked storage **technology**. **D-16** decides topology (`submission-quarantine` / `submission-clean`), Defender for Storage scanning, operations, **disabled versioning**, prohibited snapshots, and 7-day soft delete — not whether Blob is used.
- Microsoft Entra ID is the selected internal identity product (**D-16**), requiring Entra ID P1 or Microsoft 365 Business Premium for every internal-portal user. Live tenant/license/domain evidence remains gated. Entra Free is not a production fallback.
- Phone and budget-range public fields are omitted from the launch contract (**D-17**). Service Request `Assigned` is a reserved persisted value and is unreachable at launch (**D-18**).
- Normative submission requirements live in [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md); do not duplicate conflicting field/route/limit rules here.
- **D-19** is an additive WP13 correction recorded in [`decisions/D-19-PDF-INTAKE-BOUNDARY.md`](decisions/D-19-PDF-INTAKE-BOUNDARY.md). It supersedes only conflicting WP13 PDF-intake claims: intake is a minimal bounded envelope check, the custom structural-envelope parser is removed, and Clean requires both Defender approval and a resource-isolated post-upload structural/policy validator that owns encryption determination. It does not reopen D-01–D-11 and does not change **D-15**–**D-18**.
- **D-20** locks redesigned business-content source of truth with a singular append-only revision lifecycle, concrete typed schema (company/Home/values/departments/features/services/contacts/catalogs), Migration A/B global fingerprint preflight, Entra Event Hub role-assignment audit ingestion, normative `no-store` / `s-maxage` cache enforcement, and approved IA routes under `/departments/{it|marketing|event-planning}` in [`decisions/D-20-REDESIGNED-CONTENT-SOURCE-OF-TRUTH.md`](decisions/D-20-REDESIGNED-CONTENT-SOURCE-OF-TRUTH.md) and [`docs/redesigned-content-source-of-truth/`](../redesigned-content-source-of-truth/README.md). Placeholder careers are removed (**WP14E**). Location, LinkedIn, and general career applications remain prohibited. Careers CMS authoring is outside initial WP14. Initial `/privacy` and `/terms-and-conditions` are static frontend. Baseline Git tag is not a post-cutover production fallback. Portfolio backend may exist with zero rows; Portfolio UI/media is not a WP14 launch gate.
- Checkpoint 12A locks production policies and selected providers with explicit live-verification and staging-finalized gates; remaining open items in submission requirements §15 are not architecture incompleteness.

### 15.3 Official technical references

- [.NET and .NET Core support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

- [ASP.NET Core Web APIs](https://learn.microsoft.com/en-us/aspnet/core/web-api/?view=aspnetcore-10.0)

- [ASP.NET Core rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0)

- [ASP.NET Core file uploads](https://learn.microsoft.com/en-us/aspnet/core/mvc/models/file-uploads?view=aspnetcore-10.0)

- [EF Core production migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying)

- [Next.js App Router documentation](https://nextjs.org/docs/app)

- [Next.js production checklist](https://nextjs.org/docs/app/guides/production-checklist)

- [Next.js self-hosting](https://nextjs.org/docs/app/guides/self-hosting)

- [PostgreSQL versioning policy](https://www.postgresql.org/support/versioning/)

- [Azure Database for PostgreSQL overview](https://learn.microsoft.com/en-us/azure/postgresql/overview)

- [Azure PostgreSQL private networking](https://learn.microsoft.com/en-us/azure/postgresql/network/concepts-networking-private)

- [Azure Blob security recommendations](https://learn.microsoft.com/en-us/azure/storage/blobs/security-recommendations)

- [Defender for Storage malware scanning](https://learn.microsoft.com/en-us/azure/defender-for-cloud/introduction-malware-scanning)

- [Azure Communication Services Email](https://learn.microsoft.com/en-us/azure/communication-services/quickstarts/email/send-email)

- [Cloudflare Turnstile server-side validation](https://developers.cloudflare.com/turnstile/get-started/server-side-validation/)

- [Microsoft Entra ID licensing](https://learn.microsoft.com/en-us/entra/fundamentals/licensing)

- [Jordan Personal Data Protection Law No. (24) of 2023 — official English translation](https://www.modee.gov.jo/ebv4.0/root_storage/en/eb_list_page/official_translation_of_the_personal_data_protection_law_no.24_of_2023_-_stamped-2.pdf)

- [MODEE DPO accreditation criteria](https://www.modee.gov.jo/ebv4.0/root_storage/en/eb_list_page/dpo_standards.pdf)

- [Azure App Service managed identity](https://learn.microsoft.com/en-us/azure/app-service/overview-managed-identity)

- [Azure Key Vault concepts](https://learn.microsoft.com/en-us/azure/key-vault/general/basic-concepts)

- [WCAG 2.2 Recommendation](https://www.w3.org/TR/WCAG22/)

- [OWASP File Upload Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html)

- [OWASP REST Security Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/REST_Security_Cheat_Sheet.html)

- [OWASP HTTP Security Headers Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/HTTP_Headers_Cheat_Sheet.html)

### 15.4 Consolidated internal baselines

- A_Square_Website_Requirements_v0.1.docx, with later approved scope decisions taking precedence.

- A_Square_Public_Website_Database_Guide_v1.0.docx.

- A_Square_Public_Backend_Implementation_Plan_v1.0.docx.

- A_Square_Estimated_Monthly_Costs_v1.0.docx for deployment-budget assumptions only.

> **AUTHORITATIVE HANDOFF:** Implementation should proceed from these Markdown files plus approved UI design assets and final management/privacy sign-offs. When an older planning document conflicts with this design, the locked decisions and decision register here take precedence.
