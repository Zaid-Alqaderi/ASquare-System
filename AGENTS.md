<!-- BEGIN:nextjs-agent-rules -->

# This is NOT the Next.js you know

This version has breaking changes — APIs, conventions, and file structure may all differ from your training data. Read the relevant guide in `node_modules/next/dist/docs/` (resolved from this file's directory; in monorepos the `next` package may not be visible from the repo root) before writing any code. Heed deprecation notices.

This block is written and re-added by `next dev` — verify at `node_modules/next/dist/server/lib/generate-agent-files.js`. Removing it from a diff only re-creates the uncommitted change; committing it with your work keeps the tree clean.

<!-- END:nextjs-agent-rules -->

# A Square repository rules

## Repository map

- The Next.js public website stays at the repository root (`src/`).
- ASP.NET Core lives under top-level `backend/`.
- Backend today: Host, Persistence (`PublicWebsiteDbContext`), Departments, CompanyContent, Portfolio, Careers, Submissions, and Content Governance modules (`Modules/{Departments,CompanyContent,Portfolio,Careers,Submissions}/{Domain,Application,Infrastructure,Api}` plus `Modules/ContentGovernance/{Domain,Infrastructure}`), Functional/Integration/Architecture tests.
- `GET /api/v1/departments` is implemented and PostgreSQL-backed.
- `GET /api/v1/departments/{slug}` is implemented and PostgreSQL-backed; Department Detail embeds published services including each service `slug`.
- The `services` table and deterministic production seed exist. Service slugs are implemented via `AddServiceSlugs` with per-department unique `(department_id, slug)`, kebab-case CHECK, and candidate key `ak_services_id_department_id`. `GET /api/v1/services` is implemented and PostgreSQL-backed, supports the optional canonical department filter, and exposes service `slug`.
- Company Content persistence exists through `20260814025043_AddCompanyContent`. `GET /api/v1/site` is implemented and PostgreSQL-backed; **WP14E** returns the published `A Square` profile from the published revision, including typed Home blocks, ordered values, and contact channels from the published contact catalog (Email then Instagram).
- Portfolio persistence exists through `AddPortfolio`. `GET /api/v1/portfolio` is implemented and PostgreSQL-backed with optional department/featured filters and paging. The initial production seed contains zero Portfolio items and zero Portfolio media rows. Media is not exposed in this slice.
- Persistence continues after `20260815130000_HardenPublicReadBackend` with `20260815221617_AddServiceSlugs`, `20260815221658_AddSubmissionFoundation`, `20260826194735_AddContentSourceOfTruthFoundation` (Migration A), and `20260826200109_ApplyRedesignedContentBaseline` (Migration B). The production Department seed contains exactly `it-solutions`, `event-coordination`, and `marketing`; canonical Department slugs, stored public URL schemes, and **D-20** `public_route_key` allowlist (`it`, `marketing`, `event-planning`) are database-enforced. **WP14D** implemented the typed content schema, immutable-history trigger `ASQ01`, seven-root redesigned baseline, and PostgreSQL tests. **WP14E** projects published revisions and catalogs on the public read APIs and cuts the Next.js site over to those APIs with no runtime hardcoded business-content fallback.
- Careers persistence exists through `AddCareers`. `GET /api/v1/career-opportunities` and `GET /api/v1/career-opportunities/{slug}` are implemented and PostgreSQL-backed with optional department/engagementType filters and paging. The initial production seed contains zero career opportunities and zero opportunity skills.
- Submissions four-layer module and foundation tables exist via `AddSubmissionFoundation` (`career_applications`, `cv_files`, `service_requests`, `service_request_attachments`, `career_application_status_history`, `service_request_status_history`, `notification_outbox`). **WP13** implements public submission acceptance backend routes (`GET /api/v1/submission-settings`, `POST /api/v1/service-requests`, `POST /api/v1/career-opportunities/{slug}/applications`) with fail-closed readiness, Turnstile, limiters, streaming multipart, Blob quarantine staging, idempotency, and acceptance outbox rows. Production enablement switches remain **false**; Blob scan-result processing, the isolated post-upload structural/policy validator, receipt/email workers, and the internal portal remain **target but not yet implemented**. PDF intake is bounded to the **D-19** envelope checks (extension, byte limits, exact header, bounded terminal `%%EOF` window, SHA-256, server-assigned content type); it does not parse PDF structure, and quarantine plus `PendingScan` is not a structural-safety or Clean claim. Temp-spool bookkeeping is an instance-local SQLite ledger with per-slot operating-system lock fencing. Service is **optional** on service requests (`ServiceId` nullable for department-scoped requests). Checkpoint 12A locks **D-15** (privacy/retention), **D-16** (Blob topology, Defender for Storage, ACS Email, Entra), **D-17** (Turnstile and runtime controls), and **D-18** (launch workflow). Remaining items are live verification and staging-finalized numbers.
- Forwarded headers trust only explicitly configured proxy IPs or narrow CIDRs. The API supplies `nosniff`, frame denial, no-referrer, and restrictive Permissions Policy headers; frontend/edge integration owns CSP.
- SharedKernel remains deferred until a genuine cross-module primitive is required. CORS remains deferred. **WP14E** implemented public-read frontend API integration. Persistence composition is governed by **D-PERSIST**. The approved Portfolio department edge is **D-PORTFOLIO-DEPT**. The approved Careers department edge is **D-CAREERS-DEPT**. Approved Submissions edges are `Submissions.Infrastructure → Careers.Domain` and `Submissions.Infrastructure → Departments.Domain` (**D-12**). Approved Content Governance edges are `ContentGovernance.Infrastructure → CompanyContent.Domain` and `ContentGovernance.Infrastructure → Departments.Domain` (**D-20**). Checkpoint 12A production-policy records are **D-15** through **D-18**. The additive WP13 PDF intake boundary is **D-19**. The redesigned content source of truth is **D-20**; WP14D implemented schema/baseline persistence, and WP14E implemented public-read projection plus frontend cutover.
- Project conventions: [`docs/RULES.md`](docs/RULES.md).
- Authoritative design baseline: [`docs/architecture/`](docs/architecture/README.md).
- Backend runbook: [`backend/README.md`](backend/README.md).

When code and architecture disagree, stop and resolve through an approved architecture decision before continuing.

## Runtime and package policy

- Node.js: `>=24 <25`
- npm: `>=11 <12`
- npm is the only approved frontend package manager.
- `package-lock.json` is authoritative. Do not add pnpm, Yarn, or another lockfile.

## Local hosting (locked owner decisions)

- Next.js and ASP.NET Core run on separate localhost ports.
- Docker Compose provides PostgreSQL and supporting local services only.
- Developers may run the frontend and backend directly; Docker-only development is not required.
- Do not introduce a local reverse proxy at this stage.
- Production uses separate Next.js and ASP.NET Core Azure applications.

## API rollout order

- Replace frontend mocks incrementally.
- First API-backed domain: **Departments and Services**.
- Leave Project, Value, Careers, and other mocks unchanged until their corresponding frontend integration slices ship. Portfolio and Careers backend reads may ship before frontend integration.

## Code Review Rules (Codex)

Review the Git diff against the linked architecture documents. Prioritize:

1. Behavior vs intended public feature flows.
2. Architecture and module-boundary compliance.
3. Security and privacy controls.
4. Data model and API contract compatibility.
5. Missing tests or release evidence.

Additional review constraints:

- Do not treat provisional historical statuses **D-08 through D-11** as rewritten. Additive Checkpoint 12A selections live in **D-15** through **D-18**, and the additive WP13 intake-boundary correction lives in **D-19**.
- Preserve exact SYSTEM_DESIGN statuses for D-01 through D-11 (see `docs/RULES.md` Decision Tracker).
- Reject silent architecture drift: scope, endpoints, schema, security, retention, or deployment changes need an approved decision and matching documentation update.
- `next-env.d.ts` is generated and gitignored; do not edit or commit it.
