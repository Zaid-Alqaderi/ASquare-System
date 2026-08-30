---
title: "Backend Architecture"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API only"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# Backend Architecture

ASP.NET Core modular-monolith structure, module ownership, use cases, request pipeline, persistence, design patterns, and dependency rules.

> **Scope:** Public website and public ASP.NET Core API. Submissions module structure and foundation persistence exist under **D-12**; **WP13** implements public submission acceptance use cases with fail-closed production enablement. Scan-result processing, receipt/email workers, and internal inbox remain **target but not yet implemented**. Provider **products** are locked by **D-16** and **D-17**. The internal review Host is **D-13**/**D-16**/**D-18** and is not implemented. Authoritative submission rules: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).

## 6. Backend Design & Implementation

```mermaid
flowchart TB
    H["Host and API"] --> M["Feature modules"]
    M --> A["Application use cases"]
    A --> D["Domain rules"]
    I["Infrastructure adapters"] -.->|implements ports| A
    S["Shared kernel"] -.->|small shared primitives| A
    S -.->|framework-free primitives| D
```

**Current implemented modules:** CompanyContent, Departments, Portfolio, Careers (public-read), Submissions (four-layer structure + foundation persistence + **WP13 public acceptance backend**), and Content Governance/Audit (Domain + Infrastructure persistence for typed publication events and audit; no public HTTP).

**Submissions module (**D-12** + WP13):** owns `CareerApplication` and `ServiceRequest` aggregates, file metadata, status history, and notification outbox schema. **WP13** adds public POST acceptance commands, settings query, Turnstile/Blob/limiter adapters, and quarantine staging. Scan-result processing, receipt/email workers, and internal inbox remain **target but not yet implemented**. Service is **optional** on service requests. Azure Blob topology, Defender for Storage, ACS Email, and Turnstile are selected (**D-16**, **D-17**). Older mentions of separate launch-time `ServiceRequests` / `Notifications` projects are superseded by **D-12**.

SharedKernel remains deferred. Dependency direction points inward; controllers and infrastructure adapters do not own business rules.

### 6.1 Module ownership

| **Module**         | **Owned persistence**                                                                                                                                                          | **Public use cases**                                                                                                  |
| ------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------- |
| CompanyContent     | company_profile, Home/value revisions, contact_channels, contact catalog, content_baseline_applications                                                                        | Get site/Home/contact content; **D-20** typed Home blocks from the published company-profile revision (**WP14E**)     |
| Departments        | departments, features, services, department catalogs, service catalogs                                                                                                         | List/get departments; list services; validate selections                                                              |
| Content Governance | typed `*_publication_events`, content authorization audit, Entra role-assignment audit ingestion tables                                                                        | No public HTTP in WP14D; persistence only                                                                             |
| Portfolio          | portfolio_items, portfolio_media                                                                                                                                               | List published portfolio items with optional department/featured filters and paging                                   |
| Careers            | career_opportunities, opportunity_skills                                                                                                                                       | List/get publicly visible opportunities                                                                               |
| Submissions        | career applications, service requests, CV/attachment metadata, `career_application_status_history`, `service_request_status_history`, notification_outbox (foundation present) | **WP13:** settings GET; career/service POST acceptance (fail-closed); internal inbox queries/commands remain deferred |
| Shared/Host        | none                                                                                                                                                                           | ProblemDetails, clock, IDs, configuration, middleware, OpenAPI, health, composition                                   |

### 6.2 Solution structure

| **Project/folder**                                | **Responsibility**                                                                                                                        |
| ------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- |
| A.Square.PublicApi.Host                           | Process entry point, composition root, middleware, controllers, health, OpenAPI                                                           |
| A.Square.PublicApi.Persistence                    | `PublicWebsiteDbContext`, single migration stream, EF model-contributor contract (D-PERSIST)                                              |
| BuildingBlocks.SharedKernel                       | Small shared primitives: clock, IDs, error/result abstractions; no feature rules (deferred until a genuine cross-module primitive exists) |
| Modules/\<Feature\>/Domain                        | Entities, value objects, invariants, domain services; framework-free                                                                      |
| Modules/\<Feature\>/Application                   | Commands, queries, DTO projections, ports, validation, transaction orchestration                                                          |
| Modules/\<Feature\>/Infrastructure                | EF mappings/repositories, Blob, email, bot, telemetry adapters; registers `IEntityModelContributor`                                       |
| Modules/\<Feature\>/Api                           | Controllers, transport DTOs, endpoint policies, response mapping                                                                          |
| Modules/ContentGovernance/Domain+Infrastructure   | Typed publication events and audit persistence (**D-20** / WP14D); no Application/Api host in this package                                |
| Future internal Host (target)                     | Separate authenticated Host for submission review (**D-13**); not part of public Host                                                     |
| tests/Unit\|Integration\|Functional\|Architecture | Layered evidence and dependency-boundary enforcement                                                                                      |

### 6.3 Use-case catalog

| **Use case**       | **Application operation**                              | **Primary result**                                                                |
| ------------------ | ------------------------------------------------------ | --------------------------------------------------------------------------------- |
| Load company/about | GetSiteProfileQuery                                    | Published profile + ordered contact channels                                      |
| Browse departments | ListDepartmentsQuery / GetDepartmentBySlugQuery        | Published view models and services                                                |
| Browse services    | ListServicesQuery                                      | Published list filtered by department when supplied                               |
| Browse portfolio   | ListPortfolioItemsQuery                                | Paged published items (media persistence exists; media not exposed in this slice) |
| Browse careers     | ListOpenOpportunitiesQuery / GetOpportunityBySlugQuery | Only currently public/open opportunities                                          |
| Submit project     | AcceptServiceRequest (WP13)                            | `POST /api/v1/service-requests`; department required; service optional            |
| Apply              | AcceptCareerApplication (WP13)                         | `POST /api/v1/career-opportunities/{slug}/applications`                           |
| Send notifications | ProcessOutboxBatchCommand (target)                     | Target worker under Submissions                                                   |
| Reconcile files    | ReconcileFileScan / CleanupOrphanUploads (target)      | Target with Submissions                                                           |
| Internal inbox     | Internal queries/status commands (target)              | Separate internal Host only (**D-13**)                                            |

### 6.4 Request pipeline order

1.  Correlation/trace ID and forwarded-header handling; only explicitly configured proxy IPs or narrow CIDRs are trusted, with `ForwardLimit = 1`.

2.  HTTPS/HSTS and API-owned security headers (`nosniff`, frame denial, no-referrer, restrictive Permissions Policy). CSP remains frontend/edge-owned.

3.  Global exception mapping to safe ProblemDetails.

4.  CORS and endpoint-specific request-size limits when their frontend/submission slices are approved; CORS is absent now.

Submission POSTs then follow the locked **D-17** common prefix and **WP13** route-specific processing. Do **not** invert syntax validation and rate limiting. Host-wide steps 1–4 above do not replace this sequence.

Common prefix:

1. Validate HTTP method, media type, declared multipart envelope/boundary, `Idempotency-Key` syntax, and `X-ASQ-Turnstile-Token` syntax.
2. Acquire global, endpoint, and upload-concurrency permits.
3. Call Turnstile Siteverify and validate success, hostname, action, token age, and duplicate/expiry outcome. Failure fails closed.

Career Application after Siteverify (slug in URL): opportunity/idempotency reads → reject unavailable opportunity without body read when the contract allows → stream → normalize/inspect/fingerprint → Blob stage → transaction → `201`/replay.

Service Request after Siteverify (slugs in body): optional idempotency peek → bounded stream (any part order) → normalize including optional `serviceSlug` → Department/optional-Service reads → reject stale/mismatch before Blob/DB write → inspect/fingerprint → Blob stage only when files exist → transaction → `201`/replay.

Rules: no multipart-body read before successful Siteverify; no Blob operation before successful Siteverify; no database **write** before successful Siteverify; safe database reads only after Siteverify; Career selection may be read before its body; Service selection is read after the body provides slugs and still before Blob/DB writes; rate/concurrency acquisition after syntax/envelope validation and before Siteverify. Production enablement remains false. Adapters do not mean providers are live.

Completion logging and metrics omit form bodies, filenames, `X-ASQ-Turnstile-Token` values, storage keys, and raw IPs.

### 6.5 Persistence and migrations

- Use one PublicWebsiteDbContext (owned by `A.Square.PublicApi.Persistence` per **D-PERSIST**) and one transaction when a use case crosses its primary module boundaries that must commit together (for Submissions: submission rows + file metadata + outbox).

- Each module owns its entity configurations and query projections and registers an `IEntityModelContributor`. Controllers never expose EF entities. Persistence does not reference feature modules.

- Use PostgreSQL timestamptz and an injected UTC clock; display Jordan/local time only in presentation layers.

- Create and review idempotent migration scripts or bundles in CI; do not run Database.Migrate() on normal production startup.

- Apply migrations to staging first, run smoke/integration tests, back up before destructive changes, and document forward-fix/restore handling.

- Seed the company profile, three departments, initial services, and any approved portfolio/opportunity content through reviewed data scripts **until** the **D-20** guarded baseline. **WP14D** implements Migration A (`AddContentSourceOfTruthFoundation`) and Migration B (`ApplyRedesignedContentBaseline`): Migration A leaves the four new root tables empty and removes mutable `HasData` from the current model; Migration B runs global legacy fingerprint preflight, inserts exactly seven new stable roots (manifest UUIDs) plus immutable revisions and typed `SystemBaseline` publication events, then records `content_baseline_applications`. After Migration B, runtime edits flow through the authenticated internal revision model; startup must not seed or overwrite. The first published privacy-policy version (`privacy-YYYY-MM-DD-vN`) is a **D-15** live publication gate, not a value to invent in seed scripts.

- **D-20 module ownership (implemented in WP14D):** CompanyContent owns company profile/Home/values/contact channels, **contact catalog**, and baseline-application records; Departments owns departments, features, services, **department catalogs**, and **service catalogs**; Careers owns opportunities/skills (public-read; CMS outside initial WP14); a dedicated Content Governance/Audit module owns append-only **typed** `*_publication_events` tables plus authorization/Entra assignment audit (`Human` vs `SystemBaseline` actors; paired root `published_event_id`). Portfolio remains independent with zero rows; Portfolio UI/media is not a WP14 launch gate. Service `slug` remains existing `varchar(100)`. **WP14E** implemented public-read projection and frontend cutover. Public HTTP content commands remain deferred.

- The current public-read closure migration (`HardenPublicReadBackend`) leaves exactly the approved `it-solutions`, `event-coordination`, and `marketing` Departments; it adds canonical Department-slug and stored public URL-scheme constraints without changing D-PERSIST or public DTOs/routes.

- Service slug addition is implemented as incremental migration `AddServiceSlugs` under **D-14**; `AddServices` was not rewritten. Public Services and Department Detail contracts expose `slug`.

### 6.6 Approved Portfolio cross-module edge

- Portfolio is an independent four-layer module that owns `portfolio_items` and `portfolio_media`.
- Every Portfolio item belongs to exactly one canonical Department through `department_id`.
- The only permitted cross-module project reference is `Portfolio.Infrastructure → Departments.Domain`.
- Portfolio Domain, Application, and Api must not reference Departments.
- Departments must never reference Portfolio.
- Portfolio must not reference CompanyContent.
- SharedKernel remains deferred; this edge does not justify introducing SharedKernel.
- The first public Portfolio endpoint is `GET /api/v1/portfolio` only. Detail routes, item slugs, mutations, Blob media delivery, and frontend integration remain out of this slice.
- The initial production seed contains zero Portfolio items and zero Portfolio media rows.

### 6.7 Approved Careers cross-module edge

- Careers is an independent four-layer module that owns `career_opportunities` and `opportunity_skills` in the public-read slice.
- Every career opportunity belongs to exactly one canonical Department through `department_id`.
- The only permitted Careers cross-module project reference is `Careers.Infrastructure → Departments.Domain`.
- Careers Domain, Application, and Api must not reference Departments.
- Departments must never reference Careers.
- Careers must not reference Portfolio or CompanyContent.
- SharedKernel remains deferred; this edge does not justify introducing SharedKernel.
- Public Careers endpoints in this slice are exactly `GET /api/v1/career-opportunities` and `GET /api/v1/career-opportunities/{slug}`.
- **WP13** implements Application/CV and service-request acceptance routes with private Blob quarantine staging, Turnstile, limiters, and acceptance outbox rows. Scan-result processing, receipt/email workers, and internal inbox remain deferred. Foundation tables exist via `AddSubmissionFoundation`. There is no spontaneous/general application workflow. Service is **optional** on service requests.
- The initial production seed contains zero career opportunities and zero opportunity skills.

### 6.8 Submissions module and edges (foundation + WP13 public acceptance)

See **D-12** and [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).

- Four-layer `Modules/Submissions` exists with separate `CareerApplication` and `ServiceRequest` aggregates and foundation persistence via `AddSubmissionFoundation`.
- Approved cross-module edges (implemented):
  - `Submissions.Infrastructure → Careers.Domain`
  - `Submissions.Infrastructure → Departments.Domain`
- **WP13** public routes implemented (fail-closed): `GET /api/v1/submission-settings`, `POST /api/v1/service-requests`, and `POST /api/v1/career-opportunities/{slug}/applications`. Scan-result processing and outbox workers remain deferred.
- Transient upload spooling lives in Submissions.Infrastructure behind an Application port. It is an instance-local SQLite ledger (`wp13-spool-v2` root; `spool.db`, `spool-locks`, `data/`) with per-slot operating-system lock fencing. One component owns every spool mutation statement; the ledger is not an EF Core context and is never reached from a controller.
- Public acceptance uses **owned, non-pooled** database sessions rather than the request-scoped context. The session owns the physical `NpgsqlConnection` and an externally begun `NpgsqlTransaction`; EF enlists through `UseTransaction` with `transactionOwned: false` so disposing the DbContext never commits, rolls back, or disposes the underlying transaction. A connection whose outcome is unknown after cancellation must be destroyable instead of returned to a pool and reused. Ambiguous handoff clears the change tracker, disposes the non-owning context/wrapper without network I/O, and hands only the raw transport to the cleanup supervisor for bounded rollback/close.
- A cleanup supervisor reserves those owned sessions from separate acceptance and reconciliation quotas with a never-allocated safety margin, bounds each converted cleanup job by a deadline, and fails closed when no reservation is available. Reconciliation cannot borrow acceptance capacity.
- PDF intake is limited to the minimal bounded envelope checks in **D-19**; no PDF parsing package or in-process structural parser belongs in the public API. Isolated post-upload structural/policy validation is a later worker.
- Durable acceptance, scan aggregation, receipt vs staff notification timing, idempotency, and byte limits: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).
- Internal review surfaces belong to a separate Host (**D-13**), not `/admin` on the public API. Launch roles and transitions: **D-18**.
- Service slug uniqueness is per Department; composite FK pairs optional service with department (**D-14**, schema present).
- Phone and budget-range are omitted from the launch public contract (**D-17**). Service Request `Assigned` is reserved and unreachable at launch (**D-18**).

## 7. Design Patterns & Dependency Rules

### 7.1 Architectural patterns

| **Pattern**                | **Applied here**                                                      | **Guardrail**                                                                |
| -------------------------- | --------------------------------------------------------------------- | ---------------------------------------------------------------------------- |
| Modular monolith           | One public API deployable divided by business capability              | No module reaches into another module's DbSet from a controller              |
| Clean/hexagonal boundaries | Domain/Application inside; API/Infrastructure outside                 | Dependency direction is inward; domain is framework-free                     |
| Vertical use-case slices   | Each query/command owns validation, orchestration, mapping, and tests | Avoid one giant service per entity                                           |
| CQRS-lite                  | Separate read queries from state-changing commands                    | No separate database or event bus required at launch                         |
| Dependency injection       | Host composes interfaces and adapters                                 | No service locator or static infrastructure access                           |
| Unit of Work               | EF Core DbContext commits related rows atomically                     | Do not wrap EF Core in a generic repository that removes useful capabilities |

### 7.2 Workflow and integration patterns

| **Pattern**                | **Use**                                                                                       | **Failure prevented**                                      |
| -------------------------- | --------------------------------------------------------------------------------------------- | ---------------------------------------------------------- |
| Idempotent receiver        | Submission key + normalized fingerprint + unique constraint                                   | Duplicate rows/emails after retry or double click          |
| Transactional outbox       | Commit notification jobs with submission                                                      | Accepted record lost because email failed                  |
| Adapter/ports              | File storage, email, bot, file-inspector ports (target; products locked by **D-16**/**D-17**) | Provider details leaking into business logic               |
| Strategy                   | Replaceable bot/email/file-scan implementations                                               | Lock-in and condition-heavy orchestration                  |
| Specification/query object | Reusable publication and opportunity-open predicates                                          | Frontend-only or inconsistent visibility                   |
| Compensating action        | Delete/quarantine Blob if database work fails                                                 | Orphaned private objects                                   |
| Cache-aside/revalidation   | Short public-read caching                                                                     | Unnecessary database load while preserving freshness       |
| ProblemDetails             | One safe error contract with errorCode and traceId                                            | Leaky, inconsistent or UI-specific exceptions              |
| Options + validation       | Typed environment configuration validated at startup                                          | Late runtime failure from missing limits/endpoints/secrets |

### 7.3 Explicit non-patterns

- No microservices: the scale and four-person team do not justify distributed transactions or operational overhead.

- No generic repository for every table: EF Core already provides unit-of-work and query capabilities.

- No event sourcing: append-only relational status history on the internal system is sufficient.

- No public BFF requirement: the browser may call the public API directly under strict CORS; adding a proxy is optional and must not duplicate validation.

- No employee Identity/RBAC code in the public API Host, even if application projects or the database are shared with the internal Host later (**D-13**).
