# Features 4–5 — Services and Service Requests

## Service management

The CEO may manage every Service. A Head of Department may manage only
Department-owned Services. Global Administrators and other employees cannot
manage Services. Commands require `Service.Manage` and a server-side Department
resource check.

The Website Backend owns Service roots, slugs, immutable revisions, catalog
ordering, publication state, and public reads. The Internal Backend uses the
committed public GET API and does not recreate or connect to those tables.
Existing public `GET /api/v1/services` and Department-detail contracts remain
unchanged. Physical deletion and cross-Department moves are excluded.

The reserved Internal authoring operations are list, create a draft,
edit/publish/unpublish/archive, restore, and catalog reorder. They remain
unavailable until the Website team publishes a versioned management contract.

## Service-request inbox (awaiting Website inbox contract)

CEO and the five Administration Committee members may view submitted requests.
A Head, Global Administrator who is not a committee member, and ordinary
Employee may not. Only `Clean` requests with a non-null business status enter
the inbox. A Department-only request legitimately has a null `ServiceId`.

The committed Website API does not expose an internal inbox or attachment
download route. The Internal boundary fails closed until that contract exists;
Blob/Defender state stays Website-owned.

## CEO-only workflow

Only the CEO may change service-request status, approve/reject/progress, assign,
or add an internal note. The operation records previous/new status, CEO
identity, UTC timestamp, optional note, expected version, and idempotent
operation ID atomically. Notifications are sent only when explicitly selected
by the CEO.

The historical D-18 reviewer/decision-manager roles and transition vocabulary
remain upstream history only; this project follows the CEO-only mutation rule
recorded in [DECISIONS.md](DECISIONS.md). The Internal Backend must call the
Website Backend's canonical workflow API rather than inventing a second state
machine.

## Acceptance criteria

- Heads can manage only Services in their own Department.
- Committee members and CEO can read Clean requests; all other roles are denied.
- Only CEO transition/approval commands succeed.
- Department-only requests, attachment limits, Clean-only access, duplicate operations, stale versions, and cross-scope IDOR cases are covered by tests.
