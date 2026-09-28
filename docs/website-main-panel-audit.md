# "Main Website" control panel: pre-implementation audit

**Type:** audit only. No code, migrations or configuration were changed. Findings come from reading the code and decision records; nothing was run.
**Scope:** `ASquare-System` (branch `integration/internal-system`, working tree) and the public site `ASquare-Main-Website` (`apps/web`, `apps/api` BFF), which sits next to it.
**Note on the remote:** the local checkout's `origin` is `Zaid-Alqaderi/ASquare-System`, not `a2mbyd/ASquare-System`. The branch matches.
**Out of scope (per the brief):** submission monitoring and listing. That already lives on the Services and Careers pages.

> **Status (2026-09-27):** implemented. Decisions and behaviour are recorded in
> [`D-039-WEBSITE-MAIN-PANEL.md`](internal-system/decisions/D-039-WEBSITE-MAIN-PANEL.md); the findings below describe the state *before* that build.

---

## 1. Headline findings

Several assumptions in the brief do not match the code. They change the plan.

| # | Finding | Why it matters |
|---|---|---|
| 1 | **There is no `Website` entity or table.** The Website module is content only (`company_profile`, `home_page_*`, `contact_*`, `legal_*`, `website_departments`, `portfolio_*`) plus Submissions. The internal "Websites" page is a static mock table (`frontend/src/features/services/data/websites.data.ts`, 3 hard-coded rows) with no backend. | A settings row is **new**. Nothing to extend. |
| 2 | **Submission gating already exists**, per channel, but only as **appsettings** (`Submissions:Careers|ServiceRequests|MeetingBookings:Enabled`, fail-closed default). Changing one needs a config change and a restart. | "Allow Submissions / Allow Meetings" is **not** a gap in enforcement. It is a gap in **runtime editability**. Do not invent a second gate. |
| 3 | **No availability or business-hours concept exists in Calendar or MeetingDetails.** The only one is hard-coded in the public web app (`BUSINESS_HOURS`: Mon-Fri 09:00-17:00, 30-minute steps). D-009 lists "Public-site overlap (none authorized)" as deferred. | The "Website holds only a boolean that references Calendar availability" option is not available. There is nothing to reference. |
| 4 | **The public site already calls `GET /api/v1/meeting-bookings/availability`, and the BFF proxies it, but the System has no such endpoint** (only `POST /api/v1/meeting-bookings`). The web silently falls back to its hard-coded hours. | A dangling contract. The server never says a slot is taken, and it never validates hours. |
| 5 | **The CMS is not a route.** `NEXT_PUBLIC_CMS_PREVIEW=true` on a web deployment turns every page into the editor shell (device frame + inspector). | A "CMS link" is the URL of a CMS-enabled deployment, not a deep link into the site. Turning it on for the production site puts every visitor in the editor shell. |
| 6 | **Nothing pulls SEO metadata from the public site.** Title, description, keywords and OG values are constants in `apps/web/src/shared/config/metadata.config.ts`. | Reading them means scraping HTML, or (better) moving the source of truth into the System. |
| 7 | **`ApiKey` already exists in another form**: Identity's `MachineClient` (`main-website-api`) with hashed credentials, rotate and revoke. Secrets are HMAC-hashed, so they cannot be shown, only rotated (shown once). | The panel should call Identity, not store a key on a Website row. |

---

## 2. Task-by-task findings

### 2.1 Website entity / schema (task 1)

- **Model:** no `Website` / site-settings entity. The closest is `CompanyProfile` (`Website.Content.Domain/CompanyProfile.cs`: name, tagline, definition, story, mission, vision, values, publish flags). It is marketing copy, not configuration.
- **`ApiKey`, `MetadataDescription`, `CmsVersionLink`:** none of the three exists in any entity, DTO, migration or config. (Grep hits for "ApiKey" are only the Resend e-mail key.)
- **DbContext / migrations:** one `InternalSystemDbContext`, one migration stream (D-007). Each Website submodule has a mapping-only `*.Persistence` contributor. The Website tables were created by `20260924232851_AddWebsiteContentAndCms`, `20260924232845_AddServices`, `20260924232857_AddCareers` and `20260924232903_AddWebsiteSubmissions`.
- **Ownership / "logic stays local":** *partly confirmed, with a correction.* D-016 is "Persistence Project Layout". It does not say Website "keeps logic local". What it says:
  - Every table-owning module has a mapping-only `*.Persistence` project (no writable-`DbContext` reference).
  - Module `Infrastructure` projects reach the database through `IInternalSystemDbSession`, or a port implemented in central Persistence.
  - D-034 adds: "Its split between local and central logic is intentional."
  - In the code, Website logic **is** local: `AcceptCareerApplicationHandler`, `AcceptServiceRequestHandler`, `AcceptMeetingBookingHandler`, `SubmissionSettingsQueries` all live in `Website.Submissions.Infrastructure` and use `IInternalSystemDbSession`. The central Persistence project holds command/query code for Profiles, Calendar, MeetingDetails, Vendors, Tasks, Files and EmploymentPortal, not for Website.
  - **Binding rule for new tables:** D-034 requires exactly one write-owning module per table. Today: Website.Cms is the sole writer of content tables, Website.Submissions owns intake tables (D-031, D-032, D-034).

### 2.2 Existing settings / flag conventions (task 2)

Three conventions are in use. A new toggle must pick one, not add a fourth.

| Convention | Where | Editable at runtime? |
|---|---|---|
| **Host config, bound to `IOptions`** | `SubmissionsOptions` (`Careers/ServiceRequests/MeetingBookings.Enabled`, default `false` = fail-closed) and `SubmissionsWorkerOptions.Enabled`; values in `appsettings.json` (`true`) and `appsettings.Example.json` (`false`) | No (restart) |
| **Per-row boolean in a table** | `meeting_types.is_active`, `services.is_published` / `is_archived`, `departments.is_active`, `*.is_published` on content roots, `portfolio_items.is_featured` | Yes (via the owning writer) |
| **Lifecycle state, not a boolean** | `career_opportunities.status` (`Draft/Open/Closed/Archived`) plus `PublishedAt` / `Deadline` | Yes |

There is **no** feature-flag table, no per-module settings row and no site-settings table. Nothing uses `IOptionsMonitor` or `IOptionsSnapshot` for these flags.

**Convention finding:** the submission gate is the only *site-level* switch, and it is a Host option. Making it runtime-editable means either reading a new DB row in the three `Accept*Handler`s and `SubmissionSettingsQueries` (keeping the option as a hard kill-switch), or moving to `IOptionsMonitor` (still edited through config, not through a panel).

### 2.3 Submission gating (task 3)

| Channel | Endpoint | Reads a flag before accepting? | Behaviour when off |
|---|---|---|---|
| Career applications | `POST /api/v1/career-opportunities/{slug}/applications` | **Yes**: `Submissions:Careers:Enabled` (`AcceptCareerApplicationHandler.cs:39`) | `503 ASQ-DEPENDENCY-UNAVAILABLE` |
| Service requests | `POST /api/v1/service-requests` | **Yes**: `Submissions:ServiceRequests:Enabled` (`AcceptServiceRequestHandler.cs:44`) | `503` |
| Meeting bookings | `POST /api/v1/meeting-bookings` | **Yes**: `Submissions:MeetingBookings:Enabled` (`AcceptMeetingBookingHandler.cs:29`) | `503` |

- The flags are published to the public site by `GET /api/v1/submission-settings` (`AllowAnonymous`, `NoStore`). The web already renders a Closed state from them (`MeetingBooking.Closed.tsx`, `toSubmissionSettingsState`).
- The Careers handler also enforces per-opportunity eligibility (`Status = Open`, `PublishedAt <= now`, `Deadline` not passed, department page published). The Services handler requires the department and service to be published and not archived.
- **Gaps:**
  - The gate is not runtime-editable (see 2.2).
  - **Meeting bookings have no Turnstile check** (Careers and Services do: 8 references each). Neither the BFF route nor the web form adds one.
  - **No rate limiting on any submission endpoint.** The only `AddRateLimiter` in the Host is Chat's. Protection is Turnstile (two channels), idempotency keys and a request fingerprint. D-037 says rate limiting must key on `CF-Connecting-IP`, but nothing implements it for Website.
  - Meeting booking validates only the *format* of date, time and duration (30 or 60). No business-hours check, no past-date check, no lead time, and **no unique index on date/start time**, so double-booking is possible. No time zone is stored (`scheduled_date` date + `start_time` time without zone).

### 2.4 Meeting availability windows (task 4)

- **Calendar / MeetingDetails:** no availability, business-hours, free/busy, slot or recurrence concept (searched; only `time_zone_id` per entry, IANA-validated). Calendar owns *internal* entries and D-005 / D-009 say public-site overlap is not authorized. MeetingDetails inherits authorization from its parent calendar entry.
- **Public meetings** live in Website.Submissions (`meeting_bookings`, `meeting_types`), not in Calendar. `meeting_bookings` has no link to `calendar_entries`.
- **Conclusion:**
  - "AllowMeetings" is the existing `MeetingBookings:Enabled` gate; it belongs with the Website/Submissions settings.
  - The **windows are new**. They cannot live "in Calendar" because Calendar has no such config and is authorization-bound to employees.
  - **Recommended owner:** Website.Submissions (it owns bookings and would enforce the window in `AcceptMeetingBookingHandler`). This does not duplicate a scheduling system, because none exists. If product later wants "don't offer slots when staff are busy", that is a separate decision that needs a Calendar read port and an authorization ruling.
- **Also missing:** the `GET .../meeting-bookings/availability` endpoint the web already calls. Decide whether to implement it (the natural place to return window + taken slots) or delete the BFF route and web fetch.

### 2.5 Availability windows for Services / Careers intake (task 5)

- **Careers:** a window concept **already exists per opportunity**: `PublishedAt` to `Deadline`, enforced at intake. There is no site-wide "accepting applications between X and Y".
- **Services:** none. Only per-service `is_published` / `is_archived` and per-department publish state.
- **Shape recommendation (for Amby to confirm):** do not force one primitive.
  - Services and Careers need a simple **date-range window** (`opens_at`, `closes_at`, nullable) layered on the existing gate.
  - Meetings need a **weekly schedule** (weekdays, start/end, step, time zone) plus optional lead time and horizon.
  - The reusable part is small: an optional `opens_at` / `closes_at` on each channel's setting. The meetings schedule is meetings-only.
  - Careers per-opportunity `Deadline` stays as is; the site-wide window is an additional, coarser cut-off.

### 2.6 CMS version link (task 6)

- **How the frontend exposes it:**
  - `apps/web/src/features/cms/config/cms.config.ts`: `isCmsPreviewEnvEnabled()` reads server env `NEXT_PUBLIC_CMS_PREVIEW` (`"1"` / `"true"`). `.env.example` sets it to `false`.
  - When on, `CmsPreviewProvider` wraps the whole app in a host shell: an `EditorDeviceShell` plus an iframe of the same page with `?cmsFrame=1`. There is **no separate `/cms` route**, no per-page deep link, and the CSP is relaxed (`allowCmsFrame`) only when the flag is on.
  - Writes go browser to BFF `/api/v1/cms/*` (`apps/api/src/routes/cms-v1.ts`) to System `/api/v1/cms/*`.
- **Static vs generated:** it is a **deployment property**, not per-page. The link is "the origin of a web deployment with `NEXT_PUBLIC_CMS_PREVIEW=true`". The natural store is a config value (or one nullable column), not something generated per page.
- **Readiness caveats (verified in code, not run):**
  - The web doc `docs/cms/BACKEND_INTEGRATION_READINESS.md` says CMS auth is a placeholder and the only gate is the env flag.
  - The BFF validates `expectedRowVersion` as an **integer** (`cms-v1.ts`, `isRowVersion`); the System's `CmsPublishRequest` / update request take a **Guid** (`ExpectedRowVersion`, since D-033). The two contracts disagree, so publish through the BFF likely fails validation until aligned.
  - System-side, `CmsContentAuthorizationFilter` requires a current **employee** with CEO or global Administration. I did not trace whether the BFF's machine-client calls satisfy it.
- **Do not redesign the inspector**; this panel only needs to link to the CMS deployment (and could show whether it is reachable).

### 2.7 Metadata read (task 7)

- **Current sources:** `SITE_TITLE` and `SITE_DESCRIPTION` are string constants in web source (`metadata.config.ts`), with hard-coded keywords, authors, OG type and Twitter card. Environment inputs are `PUBLIC_SITE_URL` (canonical, `metadataBase`) and `GOOGLE_SITE_VERIFICATION`. `robots.ts` is fixed to `allow: "/"`. `sitemap.ts` is a static route list plus careers and department pages fetched from the API. The favicon is the file `app/icon.png`. No OG image, no analytics ID, no per-page metadata (only `policies-and-terms` sets its own).
- **Existing pull mechanism:** none. Nothing in the System, BFF or web fetches or caches live meta tags. `GET /api/v1/site` (`SiteProfileDto`) carries name, tagline, definition, story, vision, values and contact channels, no SEO fields.
- **Implication:** showing "live metadata" today means a new fetch job (HTML scrape of the public site, brittle). Making the System the source of truth and pushing it through `/api/v1/site` needs a schema change plus a small web change to read it in `buildSiteMetadata()`.

---

## 3. Deliverable table

Legend: **Backend support** = Y (exists as needed), P (partial), N (none). **Migration** = whether the recommended design needs a DB migration.

| Field / toggle | Purpose | Existing backend support | Owning module | Migration needed |
|---|---|---|---|---|
| **ApiKey** (BFF credential) | Show which credential the public site uses; rotate or revoke it | **P.** Identity `MachineClient` + `MachineClientCredential` (hashed, `internal-api/v1/machine-clients` rotate / revoke, `Worker` policy, audit code `MachineClientCredentialRotated`). No key on any Website entity. Secrets cannot be displayed, only rotated. No code path creates the production client (only `IdentityWebsiteBffMachineClientSeeder`, run from `DevelopmentSeeding`). | **Identity** (Website only links / calls) | **N** to expose rotate; N if the panel stores nothing |
| **MetadataDescription** (+ title, keywords, OG) | Meta description and related SEO text for the public site | **N.** Constants in `apps/web/.../metadata.config.ts`; nothing in the System | **Website** (new settings row) | **Y** if stored in System (recommended); N if display-only |
| **CmsVersionLink** | Link from the panel to the CMS editor | **N.** No such field. CMS is env-flag `NEXT_PUBLIC_CMS_PREVIEW` on a deployment | **Website** (a config URL) | **N** if kept in Host config / env; **Y** (1 column) if editable in the panel |
| **AllowSubmissions: Careers** | Accept or stop career applications | **Y (config only).** `Submissions:Careers:Enabled`, `AcceptCareerApplicationHandler.cs:39`, published by `GET /api/v1/submission-settings` | **Website.Submissions** | **Y** to make it runtime-editable; N to keep config |
| **AllowSubmissions: Service requests** | Accept or stop service requests | **Y (config only).** `Submissions:ServiceRequests:Enabled`, `AcceptServiceRequestHandler.cs:44` | **Website.Submissions** | **Y** / N as above |
| **AllowMeetings** | Accept or stop meeting bookings | **Y (config only).** `Submissions:MeetingBookings:Enabled`, `AcceptMeetingBookingHandler.cs:29` | **Website.Submissions** | **Y** / N as above |
| **Meeting windows** (weekdays, hours, step, time zone, lead time) | Constrain bookable times | **N.** Only hard-coded in web (`BUSINESS_HOURS`); no server validation; `GET /meeting-bookings/availability` not implemented in the System | **Website.Submissions**, *not* Calendar / MeetingDetails (neither has the concept) | **Y** |
| **Services intake window** (`opens_at` / `closes_at`) | Accept service requests only between two instants | **N.** Only per-service `is_published` / `is_archived` | **Website.Submissions** (setting) | **Y** |
| **Careers intake window** (site-wide) | Accept applications only between two instants | **P.** Per-opportunity `PublishedAt` / `Deadline` is enforced; no site-wide window | **Website.Submissions** (setting); per-opportunity stays in **Careers** | **Y** for a site-wide window; N to rely on per-opportunity |
| Meeting types active | Turn `general` / `project` / `partnership` / `service` on or off | **Y.** `meeting_types.is_active`, checked in `AcceptMeetingBookingHandler` | **Website.Submissions** | **N** |
| Privacy policy version (read-only) | Show the version submissions are stamped with | **Y.** Derived from the published privacy document in `SubmissionSettingsQueries` | **Website.Content** | **N** |
| Submission limits (CV / attachment size, count, extensions) (read-only) | Show what the forms accept | **Y.** Constants in `SubmissionFileLimits` / `SubmissionPublicSettings`, already in `submission-settings` | **Website.Submissions** | **N** (read-only) |

---

## 4. Other controls a "Main Website" panel could offer

Listed so Amby can choose. Marked **Y / P / N** for existing backend support.

**Availability and gating**
- Maintenance mode / site-wide closed banner: **N.** (The web shows `ContentUnavailable` only when a content fetch fails. No flag.)
- Per-channel "closed" message text: **P.** `MeetingBooking.Closed` is a `CmsEditable` node; whether the text persists depends on the CMS path map.
- Lead time and booking horizon (min hours ahead, max days out): **N.**
- Blackout dates / holidays: **N.**
- Slot capacity / buffer between meetings, and a double-booking guard: **N.** (No unique index today.)
- Allowed durations: **P.** Fixed `30, 60` in `MeetingBookingDurations.All` (domain constant).
- Business time zone: **N** (none stored for bookings).

**Abuse protection**
- Submission rate limits per channel: **N** (only Chat has a limiter; D-037 says key on `CF-Connecting-IP`).
- Turnstile on / off per channel: **P.** Careers and Services verify it; Meetings does not. Secret is `Turnstile:SecretKey`.
- Attachment / CV limits editable: **P.** Read-only constants today.

**SEO and identity**
- Site title, description, keywords, authors: **N** (constants in web).
- OG image and Twitter card values: **N** (no OG image defined).
- `robots` index / noindex toggle (needed for staging): **N.** Hard-coded `index/follow`, `allow: "/"`.
- Canonical / public site URL: **P.** Env `PUBLIC_SITE_URL` on the web app.
- Google site verification: **P.** Env `GOOGLE_SITE_VERIFICATION`.
- Sitemap inclusion rules: **N** (static route list + dynamic careers and departments).
- Favicon / logo override: **N** (file-based `app/icon.png`; `public/brand`).
- Analytics ID: **N.** Nothing found in the web app.

**Contact and social**
- Contact channels (email, phone, social, address): **Y.** `contact_channels` (types in `ContactChannelTypes`), CMS-editable for label / value / URL; add, remove and reorder are deferred.
- Footer / social links: **P.** The footer uses static `shared/config/links.config.ts`, not the CMS channels.

**Operations**
- Cache / rebuild trigger: **not needed as such.** The web is `force-dynamic` and the proxy sets `Cache-Control: no-store`. A "revalidate" button would have nothing to clear.
- Health / connectivity read-out (web `/health`, BFF `/health`, BFF-to-System machine auth): **P.** Endpoints exist; no aggregate.
- Last publish / who published: **Y.** `*_publication_events` and `content_authorization_audit_events` (Cms-owned).
- Worker switches (`Submissions:Workers:Enabled`, outbox polling): **Y (config).**
- Rotate / revoke the BFF credential: **Y** (Identity), see the table.
- CMS enable flag and who may edit: **P.** Deployment env flag; System filter allows CEO and global Administration.
- Audit of every panel change through `ISharedAuditEventWriter` (D-034): **Y** (writer exists; needs wiring).

---

## 5. Open decisions and assumptions (need Amby's input before implementation)

1. **Where settings live.** DB-backed singleton row (runtime-editable, audited) vs staying in appsettings (restart). *Recommendation:* a DB row, with the existing `Enabled` options kept as a hard kill-switch (effective value = config AND db). The DB default must be fail-closed, and the migration should seed current values (`appsettings.json` has all three `true`; the example file has them `false`).
2. **Table owner (D-034: one writer per table).** Options: Website.Submissions for intake toggles / windows and Website.Content (Cms after the merge) for metadata / identity, or one small new settings owner. Needs a ruling.
3. **Singleton vs multi-site.** The mock page lists 3 sites. Assumption: a single Main Website row (`key = main`). Confirm.
4. **Who may change what.** D-036 gives Administration Committee read and CEO-only writes for submissions; D-031 gives CMS edit to CEO + global Administration. Which applies to toggles, windows, metadata and credential rotation?
5. **Meetings model.** Business time zone (Asia/Amman?), weekly hours, step, lead time, horizon, capacity, blackout dates. And: implement `GET /meeting-bookings/availability` in the System, or remove the BFF route and web fetch?
6. **Calendar link.** Should booked meetings appear in the internal Calendar, or should staff busy-time reduce availability? D-009 currently authorizes neither; it needs its own decision.
7. **Window shape.** One shared primitive vs meeting schedule + date-range windows (recommended in 2.5).
8. **Behaviour when closed.** Keep `503 ASQ-DEPENDENCY-UNAVAILABLE`, or return a clearer status / code plus a message the web can show? (Changing the code touches the BFF and web parsers.)
9. **CMS link semantics.** Which URL, and is the CMS a separate (staging) deployment? Enabling `NEXT_PUBLIC_CMS_PREVIEW` on production turns the whole public site into the editor shell. Also confirm we want the panel to link only, given the two open CMS caveats (integer vs Guid row version; employee-vs-machine authorization).
10. **Metadata source of truth.** System as source (push through `/api/v1/site`, web reads it) vs pull from the live site. *Recommendation:* System as source. Also: site-wide only, or per-page? Include OG image, robots and favicon in scope?
11. **API key panel.** Show only client id, status and created / rotated times (no secret can be shown), with rotate and revoke? Who may rotate, and how is the production `main-website-api` client created (no code path exists today)?
12. **Security items found on the way.** Add Turnstile and rate limiting to meeting bookings, a double-booking constraint and server-side hours validation. In scope for this panel work, or a separate ticket?
13. **Route naming.** The Website module has only public `/api/v1/*` and `/api/v1/cms/*` routes. New admin endpoints need a home (for example `api/internal/v1/website/...`) and the CSRF / CORS rules from D-037.
14. **Launch classification.** Which items are pre-launch (likely: gate editing, credential rotation, meeting Turnstile) and which are post-launch?

---

## 6. Method and limits

- Read-only. Modules inspected: Website (Content, Cms, Submissions), Careers, Services, Organization, Calendar, MeetingDetails, Identity (machine clients), the Host configuration, and decisions D-005, D-009, D-016, D-026, D-027, D-031, D-032, D-034, D-036, D-037. On the public site: `apps/web` (config, CMS, metadata, meetings hooks) and `apps/api` (BFF routes).
- **Services module:** only `Domain` and `Persistence` projects exist. The single writer of `services*` is `ServiceManagementCommandHandler` inside Website.Submissions (D-034); the internal service endpoints live in `Organization.Api` (`DepartmentServicesController`). **Organization** is relevant only through `departments.is_active` checks.
- Not verified at runtime: BFF-to-System behaviour of `/meeting-bookings/availability`, the CMS publish path, and machine-client authorization against `CmsContentAuthorizationFilter`. They are marked as such above.
- The working tree also contains unrelated uncommitted chat work; it does not affect these findings.
