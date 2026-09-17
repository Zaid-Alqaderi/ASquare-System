# Features 2–3 — Careers and Career Applications

## Career opportunity management

The CEO may manage every opportunity. A Head of Department may manage only
opportunities owned by that Head's Department. Global Administrators and other
employees cannot manage opportunities. Commands require
`CareerOpportunity.Manage` and a server-side Department resource check.

The Website Backend remains the source of truth for the existing
`CareerOpportunity` root, slug, status, deadline, ordered skills, publication
state, and public read projection. The Internal Backend calls the committed
public GET API and does not duplicate the table or expose Website-owned
mutation routes. The Website working branch now publishes the protected
career-management contract under
`/api/internal-integration/v1/career-opportunities`.
The Website working branch now publishes the versioned management contract under
`/api/internal-integration/v1/career-opportunities`. Internal proxy wiring uses
the shared authenticated Website transport; no local career-opportunity copy is
allowed.

The Internal proxy authoring operations are list, create Draft, edit with
optimistic concurrency, open/publish, close, archive, and history. They call the
published Website contract rather than a local copy or an invented Website
route; typed proxy wiring and contract tests are complete.

## Career application inbox (Website inbox contract implemented)

CEO and the five Administration Committee members may view submitted
applications. A Head, Global Administrator who is not a committee member, and
ordinary Employee may not. Visibility requires a trusted committee/CEO actor,
the application's owning Department policy, and submission security state
`Clean`; `PendingScan`, `SecurityRejected`, and `ScanFailed` records stay out of
the business inbox.

The protected Website API exposes the inbox and mediated CV route under
`/api/internal-integration/v1/submissions/career-applications`. The Internal
facade proxies it and never copies submissions or Blob state locally.

## CEO-only workflow

Only the CEO may change application status, approve/reject/progress, assign, or
add an internal note. Every successful transition atomically records previous
status, new status, CEO tenant/object identity, UTC timestamp, optional note,
expected version, and an idempotent operation ID. Notifications are sent only
when the CEO explicitly selects them.

The exact status vocabulary and security gates remain owned by the Website
Backend's submission contract; the Internal Backend must not invent a second
state machine. The historical D-18 reviewer/decision-manager roles are retained
as upstream history only and are superseded for this project by the CEO-only
mutation rule recorded in [DECISIONS.md](DECISIONS.md).

## Acceptance criteria

- Heads can author only within their own Department.
- Committee members and CEO can read Clean applications; all other roles are denied.
- Only CEO transition/approval commands succeed; forged role, Department, status, actor, note, or version fields are ignored/rejected.
- Cross-Department access, non-Clean CV access, duplicate operations, stale versions, and public-route leakage fail closed.
