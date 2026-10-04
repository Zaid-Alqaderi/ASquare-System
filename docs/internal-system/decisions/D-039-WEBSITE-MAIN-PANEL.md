# D-039 — Main Website control panel: runtime settings, global schedule, meeting guards

- Status: **Implemented** (owner-directed build; audit in `docs/website-main-panel-audit.md`)
- Date: 2026-09-27
- Owner: Website.Cms (writer), Website.Content (table mapping and public read), Website.Submissions (intake enforcement)
- Related: [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md), [D-031](D-031-WEBSITE-CMS-RATIFICATION.md), [D-032](D-032-WEBSITE-SUBMISSIONS-RATIFICATION.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md), [D-037](D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md)

## Decision

1. **`website_settings`** is one singleton row (`site_key = 'main'`, enforced by a check constraint). Website.Content maps it and serves the
   public subset (`GET /api/v1/site-settings`); **Website.Cms is its only writer** (`PUT /api/internal/v1/website/settings`, guarded by `row_version`).
   Logic stays module-local per D-016 (`IInternalSystemDbSession`). It holds the three intake gates, maintenance mode, robots indexing, SEO
   description, social links, analytics id, logo/favicon paths, the business time zone and the availability schedule (jsonb).
2. **The intake gates moved from appsettings to this row.** `Submissions:{Careers,ServiceRequests,MeetingBookings}:Enabled` are removed; the
   handlers and `GET /api/v1/submission-settings` read the row on every request, so a change applies without a restart. The response shape is
   unchanged (`enabled`); `closedReason` and `availability` are additive. A missing row means everything is closed. The migration seeds all
   three gates **closed**; the Development seeder opens them once.
3. **One global schedule** (weekly windows + IANA zone, default Mon-Fri 09:00-17:00 `Asia/Amman`) applies to all three channels: meeting
   slots must fit inside a window on the 30-minute grid and be in the future; service requests and career applications are accepted only while a
   window is open (an additional gate next to a career opportunity's `Open`/`PublishedAt`/`Deadline`). A service request that books a meeting
   is bound by the meeting rules as well.
4. **Double-booking:** the handlers check for overlap and answer `409 ASQ-SLOT-UNAVAILABLE`; the database enforces it with the exclusion
   constraint `ex_meeting_bookings_no_overlap` (non-cancelled bookings), which decides concurrent requests. `GET /api/v1/meeting-bookings/availability`
   reports the day's slots from the schedule, the gate and existing bookings.
5. **Meeting bookings now require Turnstile** (like the other two channels) and all three public POSTs are **rate limited** per visitor
   (`Submissions:RateLimiting`, default 10 per 60 s). The BFF forwards the visitor address in `X-ASQ-Client-IP`; the System falls back to the socket.
6. **API key.** The public site's credential is Identity's `main-website-api` machine client, not a Website field. The migration creates the
   client row with **no credential** (nothing secret in the repo); the panel issues credentials. A rotation **adds** a credential and returns its
   secret once; the previous ones keep working until "revoke previous", so the BFF is not cut off while it is switched over. Status responses
   never contain a secret.
7. **Access:** the panel endpoints require a signed-in employee only; role-based access is deferred project-wide. The API-client endpoints can act on
   `main-website-api` only.

8. **CMS access (replaces the stored CMS link).** There is no link field: the CMS deployment's origin is server configuration
   (`Website:Cms:Origin`), never a setting. "Open CMS" in the panel calls `POST /api/internal/v1/website/cms-access` (current employee only), which
   stores an **opening token** in `identity_cms_opening_tokens` (only its SHA-256; raw = 16 CSPRNG bytes, base64url, 22 chars; **60 s, single use**)
   and returns `{origin}/cms-access#token={raw}`. The token is in the URL **fragment**, so no server, proxy log or Referer ever sees it. The panel
   opens it in a new tab and never displays, copies or stores it.
   - The CMS deployment serves a near-empty `/cms-access` page whose one inline (nonce'd) script moves the token into a same-origin
     `POST /cms-access/exchange` body. Its server relays that to the BFF (`POST /cms-access/exchange`), which calls the System's server-to-server
     `POST /internal/v1/cms-tokens/verify`, and answers with a **303 and a 30-minute HS256 session cookie** (`asq_cms`; httpOnly, Secure,
     SameSite=Strict, on the CMS origin). The relay is a 200 page plus a same-origin fetch on purpose: a SameSite=Strict cookie is not sent on a
     navigation that follows a cross-site redirect.
   - **Verify endpoint.** Anonymous by the allow-list (test-pinned), but: machine-client headers (`main-website-api`) are required, and callers outside
     `Website:Cms:VerifyAllowedNetworks` (CIDR list) get a 404. Redemption is one atomic `UPDATE ... WHERE used_at IS NULL AND expires_at > now`
     (rows affected decides), so concurrent redemptions produce exactly one winner. Every failure is the same `401 ASQ-CMS-ACCESS-DENIED`; the
     internal reason (`not_found` / `expired` / `already_used`) goes only to the audit log. Network restriction is a defence in depth: the endpoint
     must also not be routed through the public tunnel/edge.
   - **The session carries a CMS-scoped System token** (30 min, audience `internal-host-cms`) that the System accepts **only on `/api/v1/cms/*`**;
     the BFF forwards it on CMS calls so the System (not the BFF) still authorizes the editor. The BFF's own machine credentials cannot do that.
   - **CMS mode:** authorized by a verified `asq_cms` session (minted after opening-token exchange), not by an env “CMS on” flag.
     Express may use `CMS_GATE_ENABLED` as **infrastructure** to refuse page proxying without a session; that flag does not grant access.
     Next `proxy.ts` verifies the cookie and sets `x-cms-session` for the layout when valid. Missing session → public site in Next;
     hard deny of ungated CMS deployments is Express’s job when the page gate is on. Without `CMS_SESSION_SECRET` sessions cannot be verified.
     After 30 minutes the next request loses CMS mode.
   - **Rate limits:** issuance 5 per employee per 5 min; verify 20 per source IP per minute (System, the ASP.NET limiter); exchange 10 per IP per
     minute (BFF, in-memory fixed window: no new library).
   - **Audit:** `identity_cms_access_audit_log` records every attempt: outcome, employee (success), token-hash **prefix (8 chars)**, visitor IP, time and
     failure reason.
   - Configuration: System `Website__Cms__Origin`, `Website__Cms__VerifyAllowedNetworks__N`, `Website__Cms__RateLimiting__*`; BFF `CMS_SESSION_SECRET`
     (min 32 chars, shared with the CMS web deployment), optional `CMS_COOKIE_DOMAIN`.

## Consequences

- New table `website_settings`; migration `AddWebsiteSettingsAndMeetingSlotGuard` (also the exclusion constraint and the machine-client row).
  Migration `AddCmsAccessTokens` adds the two CMS tables and drops the never-released `cms_version_link` column.
  The constraint fails to apply to a database that already holds overlapping bookings.
- After deploying, an operator must open the intake channels and issue the first API credential in the panel.
- Rotating the credential needs `MACHINE_CLIENT_SECRET` updated on the public site's API service and that service restarted (it reads the
  value at start); the website itself is not redeployed.
- Settings changes are not yet written to `shared_audit_events`.
- The public site applies description, indexing, favicon and maintenance mode. Analytics id, logo and social links are stored but not yet rendered
  (the analytics script needs a CSP decision).
- The CMS row version is a GUID end to end (BFF validation and web types corrected).
