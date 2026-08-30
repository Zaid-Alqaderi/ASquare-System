# Application Rules

Use this document as the source of truth for **project conventions and working agreements**.

The authoritative **system design baseline** lives in [`docs/architecture/`](architecture/README.md). When code and architecture disagree, stop implementation and resolve the discrepancy through an approved architecture decision before continuing.

Fill in each section when the rule is decided. Leave items as `TBD` until then. Not every TBD blocks foundation work; resolve a TBD before implementing functionality it affects. Keep unresolved production-sensitive decisions explicitly tracked below.

---

## 1. TypeScript Conventions

### Naming

| Kind               | Convention | Example | Status |
| ------------------ | ---------- | ------- | ------ |
| Interfaces         | TBD        | `TBD`   | TBD    |
| Types              | TBD        | `TBD`   | TBD    |
| Enums              | TBD        | `TBD`   | TBD    |
| Generics           | TBD        | `TBD`   | TBD    |
| Props types        | TBD        | `TBD`   | TBD    |
| API response types | TBD        | `TBD`   | TBD    |

### Style

- Prefer `type` or `interface`: TBD
- Use `strict` mode extras (`noUncheckedIndexedAccess`, etc.): TBD
- Avoid `any`: TBD
- Prefer `unknown` over `any` when needed: TBD
- Nullable style (`T \| null` vs optional `?`): TBD
- Import type style (`import type`): TBD

### File organization

- Where shared types live: TBD
- Co-locate types with components/modules: TBD
- Domain type folders/names: TBD

---

## 2. Naming Conventions

| Kind                   | Convention | Example | Status |
| ---------------------- | ---------- | ------- | ------ |
| Components             | TBD        | `TBD`   | TBD    |
| Hooks                  | TBD        | `TBD`   | TBD    |
| Utilities              | TBD        | `TBD`   | TBD    |
| Constants              | TBD        | `TBD`   | TBD    |
| Files / folders        | TBD        | `TBD`   | TBD    |
| CSS / Tailwind classes | TBD        | `TBD`   | TBD    |
| Environment variables  | TBD        | `TBD`   | TBD    |

---

## 3. Project Structure

Frontend architecture: **modular monolith** at the repository root.

```
src/
  app/                 # Next.js routes only (compose features)
  shared/              # cross-cutting UI + brand
    animations/
    colors/
    components/
    config/
    hooks/
    lib/
    types/
  features/
    <model>/           # one feature per backend model
      animations/
      colors/
      components/
      config/
      hooks/
      lib/
      types/
```

Backend sibling (Departments list-read slice current):

```
backend/
  A.Square.PublicApi.slnx
  Directory.Build.props
  Directory.Packages.props
  README.md
  src/A.Square.PublicApi.Host/
  src/A.Square.PublicApi.Persistence/
  src/Modules/Departments/
  tests/A.Square.PublicApi.FunctionalTests/
  tests/A.Square.PublicApi.IntegrationTests/
  tests/A.Square.PublicApi.ArchitectureTests/
```

Backend checkpoint status:

- Runnable Host with health endpoints, ProblemDetails, Development OpenAPI, ports 5080/7080.
- Business modules: Departments, CompanyContent, Portfolio, Careers, and Submissions (`Modules/{Departments,CompanyContent,Portfolio,Careers,Submissions}/{Domain,Application,Infrastructure,Api}`).
- `GET /api/v1/departments`, `GET /api/v1/departments/{slug}`, and `GET /api/v1/services` are PostgreSQL-backed. Department Detail embeds published services including service `slug`; Services supports optional canonical department filtering and exposes service `slug`; missing and unpublished departments use the safe not-found behavior.
- `GET /api/v1/site` is PostgreSQL-backed and returns the single published Company Profile with ordered values and published contact channels; missing and unpublished profiles use the safe not-found behavior.
- Company Content persistence exists through `20260814025043_AddCompanyContent`. The deterministic production seed contains one published `A Square` profile, six ordered values, and zero contact-channel rows.
- `GET /api/v1/portfolio` is PostgreSQL-backed and returns a paged published Portfolio catalog with optional exact department and featured filters. Portfolio persistence exists through `AddPortfolio` (`portfolio_items`, `portfolio_media`). The initial production seed contains zero Portfolio items and zero Portfolio media rows. Media is not exposed by the public DTO in this slice.
- The only approved Portfolio cross-module edge is `Portfolio.Infrastructure → Departments.Domain` (**D-PORTFOLIO-DEPT**).
- `GET /api/v1/career-opportunities` and `GET /api/v1/career-opportunities/{slug}` are PostgreSQL-backed. Careers persistence exists through `AddCareers` (`career_opportunities`, `opportunity_skills`). The initial production seed contains zero opportunities and zero skills. There is no spontaneous/general application workflow in this slice.
- The only approved Careers cross-module edge is `Careers.Infrastructure → Departments.Domain` (**D-CAREERS-DEPT**).
- Submissions foundation exists via `AddSubmissionFoundation` with approved edges `Submissions.Infrastructure → Careers.Domain` and `Submissions.Infrastructure → Departments.Domain` (**D-12**). **WP13** implements public submission acceptance backend routes (`GET /api/v1/submission-settings`, `POST /api/v1/service-requests`, `POST /api/v1/career-opportunities/{slug}/applications`) with fail-closed readiness, Turnstile, limiters, streaming multipart, Blob quarantine staging, idempotency, and acceptance outbox rows. Production enablement switches remain **false**; scan-result processing, receipt delivery, internal inbox, and workers remain **target but not yet implemented**. Service is **optional** on service requests; `ServiceId` is nullable for department-scoped requests. PDF intake is bounded to the **D-19** envelope checks; quarantine plus `PendingScan` is not a structural-safety or Clean claim. Checkpoint 12A locks **D-15**–**D-18**, and **D-19** is the additive WP13 intake-boundary correction ([`docs/architecture/SUBMISSION_REQUIREMENTS.md`](architecture/SUBMISSION_REQUIREMENTS.md)).
- Service slugs exist via `AddServiceSlugs` (**D-14**): per-department unique `(department_id, slug)`, kebab CHECK, and `ak_services_id_department_id`.
- The Persistence migration stream continues after `20260815130000_HardenPublicReadBackend` with `20260815221617_AddServiceSlugs` and `20260815221658_AddSubmissionFoundation`. `HardenPublicReadBackend` removes the historical test-only Department, leaving exactly the three approved production Departments, and adds database checks for canonical Department slugs and safe stored public URL schemes.
- Forwarded headers trust no broad private network by default; deployment must explicitly configure known proxy IPs or narrow CIDRs. The Host owns API security headers (`nosniff`, frame denial, no-referrer, restrictive Permissions Policy), while CSP remains a frontend/edge integration responsibility.
- CORS remains later work. **WP14E** implemented public-read frontend API integration.
- Departments and Services persistence exists through `20260812040934_AddServices`.
- `PublicWebsiteDbContext` lives in `A.Square.PublicApi.Persistence` (see **D-PERSIST**).
- Architecture tests enforce exact internal project-reference whitelists for every production project in addition to the existing module/Persistence/Host dependency boundaries.
- SharedKernel remains deferred until a genuine cross-module primitive is required.
- Domain unit tests remain deferred until genuine domain behavior exists.
- CORS remains deferred.
  Current frontend features:

- `project` → frontend Project mock remains until the later Portfolio frontend integration slice
- Presentation-only Home/Department chrome remains frontend-owned
- Careers list is API-backed; empty published set renders the approved empty state

API-backed domains shipped so far:

- **Departments and Services** (including Service slugs; **WP14E** frontend cutover)
- **Company Content** (**WP14E** frontend cutover)
- **Portfolio** (backend read slice; frontend integration deferred)
- **Careers** (backend public-read slice; **WP14E** empty-state cutover; **WP13** maps Career Application POST fail-closed)
- **Submissions** (module + foundation persistence + **WP13 public acceptance backend**; production switches false; workers/inbox deferred)

- App Router route groups: TBD
- Server vs client component placement: TBD
- API routes / server actions: TBD
- Assets: TBD

---

## 4. React / Next.js Conventions

- Default to Server Components: TBD
- When to use `"use client"`: TBD
- Data fetching patterns: TBD
- Forms / mutations: TBD
- Error and loading UI: TBD
- Metadata / SEO patterns: TBD

---

## 5. Styling Conventions

- Styling approach (Tailwind only, CSS modules, etc.): TBD
- Design tokens / CSS variables: TBD
- Responsive breakpoints: TBD
- Dark mode: TBD
- Animation guidelines: TBD

---

## 6. Lint & Format

Configured tools:

- ESLint: `eslint.config.mjs` (Next.js + TypeScript + Prettier compatibility)
- Prettier: `.prettierrc.json`

Commands:

```bash
npm run lint
npm run format
npm run format:check
```

Boundaries:

- ESLint and Prettier ignore `backend/` so future ASP.NET files are not inspected by frontend tooling.
- TypeScript project excludes `backend/`.
- Frontend checking of existing Next.js sources remains unchanged.

Additional lint/format rules: TBD

---

## 7. Git & PR Conventions

- Branch naming: TBD
- Commit message style: TBD
- PR title / description requirements: TBD
- Required checks before merge: TBD

---

## 8. Testing Conventions

- Test runner: TBD
- Unit vs integration vs e2e: TBD
- File naming: TBD
- Coverage expectations: TBD

---

## 9. Accessibility & Content

- a11y requirements: TBD
- Copy / tone of voice: TBD
- i18n: TBD

---

## 10. Security & Environment

- Secrets handling: TBD
- Public vs private env vars: TBD
- Auth rules: TBD

---

## 11. Hosting, packages, and API order (resolved)

### Hosting and deployment

- Next.js and ASP.NET Core run on **separate localhost ports**.
- Docker Compose initially provides **PostgreSQL and supporting local services** only.
- Developers may run the frontend and backend directly; Docker-only development is not required.
- Do **not** introduce a local reverse proxy at this stage.
- Production uses **separate** Next.js and ASP.NET Core **Azure** applications.
- Future internal submission review uses a **separate** authenticated deployment (**D-13**/**D-16**); not a hidden public route. Hostname pattern `portal.<company-domain>`.

### Package management

- **npm** is the only approved frontend package manager.
- `package-lock.json` is authoritative.
- Do not add pnpm, Yarn, or another lockfile.
- Engines policy: `node >=24 <25`, `npm >=11 <12`.

### API integration order

- Replace frontend mocks **incrementally**.
- First API-backed domain: **Departments and Services**.
- Do **not** replace Projects, Values, Careers, or other mocks until their corresponding vertical slices are implemented and tested.
- Submission frontend routes (`/careers/[slug]/apply`, `/start-project`) remain unwired until Submissions and enablement gates are ready. Phone and budget-range fields stay omitted until a later owner decision (**D-17**).

### `next-env.d.ts`

- Intentionally generated and gitignored.
- Do not edit manually or commit.
- Must remain included through `tsconfig.json`.

---

## Decision Tracker

### Resolved owner / foundation decisions

<!-- prettier-ignore -->
| ID          | Decision                                                                                                 | Status   | Owner |
| ----------- | -------------------------------------------------------------------------------------------------------- | -------- | ----- |
| R-HOST | Separate local ports; Compose for Postgres/support services; no local reverse proxy; separate Azure apps | Resolved | Owner |
| R-PKG | npm only; `package-lock.json` authoritative | Resolved | Owner |
| R-NODE | `node >=24 <25`, `npm >=11 <12` | Resolved | Owner |
| R-API-ORDER | Departments & Services first; keep other mocks until their slices ship | Resolved | Owner |
| R-NEXT-ENV | `next-env.d.ts` generated, gitignored, included by tsconfig | Resolved | Owner |
| R-CURSOR | Scoped `.cursor/rules/*.mdc` introduced during foundation work | Resolved | Owner |
| D-PERSIST | `PublicWebsiteDbContext` in Persistence; module EF contributors; incremental schema; SharedKernel deferred | Approved | Owner |
| D-PORTFOLIO-DEPT | Portfolio independent module; only `Portfolio.Infrastructure → Departments.Domain` cross-module edge; zero Portfolio seed | Approved | Owner |
| D-CAREERS-DEPT | Careers independent module; only `Careers.Infrastructure → Departments.Domain` cross-module edge; zero Careers seed; applications deferred | Approved | Owner |
| D-12 | Submissions module with separate CareerApplication and ServiceRequest aggregates; Infrastructure edges to Careers.Domain and Departments.Domain only | Locked target — module + foundation persistence started; WP13 implements public acceptance routes fail-closed; workers/inbox remain unimplemented | Owner |
| D-13 | Separate internal portal/API for submission review; public enablement gated on minimum inbox and non-waivable controls | Locked target — identity product selected in D-16; live tenant evidence gated; control non-waivable | Owner |
| D-14 | Service slug column + public exposure; uniqueness per Department; composite service/department FK | Locked target — slug schema, seed, DTOs, alternate key, and composite FK implemented; service-request acceptance remains gated; slug implementation is not a remaining production gate | Owner |
| D-15 | Privacy consent copy/version, retention, DSR, incident/backup, cross-border transfer gate | Locked architecture — implementation/tooling unimplemented; first published privacy version is a live gate | Owner |
| D-16 | Blob topology, Defender for Storage, ACS Email, Entra P1/Business Premium, internal network shape | Locked architecture — selected providers; WP13 quarantine adapter implemented fail-closed; live Azure/scanner/email/Entra evidence gated | Owner |
| D-17 | Turnstile, rate-limit/multipart control types, timeout classes, omitted phone/budget at launch | Locked architecture — numbers staging-finalized; WP13 implements public-acceptance adapters fail-closed; providers are not live | Owner |
| D-18 | Launch internal roles, transition matrix, inbox/audit; assignment/reopen/correction/portal deletion deferred | Locked architecture — implementation not started | Owner |
| D-19        | WP13 PDF intake boundary: minimal bounded envelope only; custom structural parser removed; Clean requires Defender plus isolated post-upload structural/policy validation | Locked architecture — additive WP13 correction; intake implemented; isolated validator not implemented | Owner |
| D-20        | Redesigned content source of truth: PostgreSQL runtime, Migration A/B preflight, immutable revisions, Entra role assignment, dynamic fetch/cache, typed Home blocks | Locked architecture — WP14C documentation; persistence/schema/baseline implemented in WP14D; public-read APIs and frontend source-of-truth cutover implemented in WP14E; internal content-management remaining | Owner |

Full text: [`docs/architecture/decisions/D-PERSIST.md`](architecture/decisions/D-PERSIST.md), [`docs/architecture/decisions/D-PORTFOLIO-DEPT.md`](architecture/decisions/D-PORTFOLIO-DEPT.md), [`docs/architecture/decisions/D-CAREERS-DEPT.md`](architecture/decisions/D-CAREERS-DEPT.md), [`docs/architecture/decisions/D-12-SUBMISSIONS.md`](architecture/decisions/D-12-SUBMISSIONS.md), [`docs/architecture/decisions/D-13-INTERNAL-BOUNDARY.md`](architecture/decisions/D-13-INTERNAL-BOUNDARY.md), [`docs/architecture/decisions/D-14-SERVICE-SLUG.md`](architecture/decisions/D-14-SERVICE-SLUG.md), [`docs/architecture/decisions/D-15-PRIVACY-RETENTION.md`](architecture/decisions/D-15-PRIVACY-RETENTION.md), [`docs/architecture/decisions/D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`](architecture/decisions/D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md), [`docs/architecture/decisions/D-17-SUBMISSION-RUNTIME-CONTROLS.md`](architecture/decisions/D-17-SUBMISSION-RUNTIME-CONTROLS.md), [`docs/architecture/decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](architecture/decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md), [`docs/architecture/decisions/D-19-PDF-INTAKE-BOUNDARY.md`](architecture/decisions/D-19-PDF-INTAKE-BOUNDARY.md), [`docs/architecture/decisions/D-20-REDESIGNED-CONTENT-SOURCE-OF-TRUTH.md`](architecture/decisions/D-20-REDESIGNED-CONTENT-SOURCE-OF-TRUTH.md). WP14C detail: [`docs/redesigned-content-source-of-truth/README.md`](redesigned-content-source-of-truth/README.md).

Submission requirements authority: [`docs/architecture/SUBMISSION_REQUIREMENTS.md`](architecture/SUBMISSION_REQUIREMENTS.md). Internal boundary: [`docs/architecture/INTERNAL_SUBMISSION_SYSTEM.md`](architecture/INTERNAL_SUBMISSION_SYSTEM.md).

### Architecture decision register (from SYSTEM_DESIGN.md)

Statuses are preserved exactly from [`docs/architecture/SYSTEM_DESIGN.md`](architecture/SYSTEM_DESIGN.md). Do not invent approvals.

<!-- prettier-ignore -->
| ID   | Decision                                                                                | Status                                            |
| ---- | --------------------------------------------------------------------------------------- | ------------------------------------------------- |
| D-01 | English-only public launch; no translation tables                                       | Locked                                            |
| D-02 | Separate public web/API and future private operations deployments                       | Locked                                            |
| D-03 | No public accounts, employee auth, RBAC, admin/reviewer endpoints, or submission lookup | Locked                                            |
| D-04 | Next.js App Router + ASP.NET Core 10 modular monolith + PostgreSQL 18                   | Technical baseline                                |
| D-05 | 11 domain tables + notification_outbox infrastructure table                             | Technical baseline                                |
| D-06 | Request fingerprint and résumé scan fields added to enforce approved workflows          | Technical correction in this design               |
| D-07 | Controlled seed/data scripts until separate operations system exists                    | Locked for public-only phase                      |
| D-08 | Email provider behind adapter; ACS budgeted, GoDaddy SMTP conditional                   | Provider test/approval required                   |
| D-09 | PDF/DOCX, 5 MiB and rate/cache defaults                                                 | IT/management approval and telemetry tuning       |
| D-10 | Retention, privacy wording, deletion, incident and backup policy                        | Management/privacy approval required              |
| D-11 | Nginx retained only where self-hosted Next.js proxy behavior is needed                  | Deployment decision before container finalization |
| D-12 | Submissions module ownership and Careers/Departments Infrastructure edges               | Locked target architecture — module + foundation persistence started; WP13 implements public acceptance routes fail-closed; workers/inbox remain unimplemented |
| D-13 | Separate internal submission portal/API boundary                                        | Locked target architecture — identity product selected in D-16; live tenant evidence gated; control non-waivable |
| D-14 | Stable public Service slugs via incremental migration; uniqueness per Department        | Locked target architecture — Service slug column, seed, DTOs, alternate key, and composite FK implemented; service-request acceptance remains gated; slug implementation is not a remaining production gate |
| D-15 | Privacy consent copy/version, retention, DSR, incident/backup, cross-border transfer gate | Locked architecture — tooling unimplemented; first published privacy version is a live gate |
| D-16 | Blob topology, Defender for Storage, ACS Email, Entra P1/Business Premium, internal network shape | Locked architecture — selected providers; WP13 quarantine adapter implemented fail-closed; live Azure/scanner/email/Entra evidence gated |
| D-17 | Turnstile, rate-limit/multipart control types, timeout classes; phone and budget omitted at launch | Locked architecture — numbers staging-finalized; WP13 implements public-acceptance adapters fail-closed; providers are not live |
| D-18 | Launch internal roles, transition matrix, inbox/audit; assignment/reopen/correction/portal deletion deferred | Locked architecture — implementation not started |
| D-19 | WP13 PDF intake boundary: minimal bounded envelope only; custom structural parser removed; Clean requires Defender plus isolated post-upload structural/policy validation | Locked architecture — additive WP13 correction; intake implemented; isolated validator not implemented |
| D-20 | Redesigned content source of truth: PostgreSQL runtime, Migration A/B preflight, immutable revisions, integration contracts | Locked architecture — WP14C documentation; persistence/schema/baseline implemented in WP14D; public-read APIs and frontend source-of-truth cutover implemented in WP14E; internal content-management remaining |

Additive clarifications for D-03/D-05/D-08/D-09/D-10 are recorded under [`docs/architecture/SYSTEM_DESIGN.md`](architecture/SYSTEM_DESIGN.md) §15.1 without rewriting the historical D-01–D-11 wording.

### Open convention TBDs

Sections 1–2, 4–5, and 7–10 remain mostly TBD. Resolve each item before implementing work that depends on it.

Checkpoint 10A locks the submission **target architecture**. Checkpoint 12A locks production policies and selected providers in **D-15** through **D-18**. Remaining items in [`SUBMISSION_REQUIREMENTS.md`](architecture/SUBMISSION_REQUIREMENTS.md) §15 are live verification and staging-finalized numbers, not architecture incompleteness. Do not treat historical **D-08 through D-11** rows as rewritten; additive 12A selections live in D-15–D-18. **D-19** is a later additive WP13 correction and does not reopen any of them.
