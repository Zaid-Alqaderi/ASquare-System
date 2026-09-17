# Feature 1 — Website Content Management

## Authorization

Only Global Administrator and CEO may access or mutate website content. Required capability: `Content.Manage`.

Internal reads use `Content.ReadInternal`; the approved role matrix currently
grants both capabilities to Global Administrator and CEO only. Mutations additionally
fail closed unless an `IContentMutationReadiness` adapter confirms the external
Entra audit-ingestion dependency is ready. Tests provide a deterministic adapter;
production does not contain a fallback.

## Existing source of truth

The pinned upstream backend already implements D-20 typed, append-only content persistence for:

- Company/Home profile
- Home content blocks
- Company values
- Contact channels and contact catalog order
- Departments
- Department features
- Services
- Department and service catalogs
- Typed publication events and immutable-history enforcement

Public reads already project only published revisions through `/api/v1/site`, `/api/v1/departments`, `/api/v1/departments/{slug}`, and `/api/v1/services`.

Do not replace this model with a generic JSON CMS table or mutate existing revision rows.

## Lifecycle

### Read

Internal detail responses include the stable root, active draft, published revision, row version, available history metadata, and whether the root is archived.

### Save draft

1. Require `expectedVersion`.
2. Validate typed fields and child collections.
3. Insert a new immutable revision and immutable children.
4. Move `active_draft_revision_id` to the new revision.
5. Increment the stable root's `row_version`.
6. Never update the previous draft row.

### Publish

1. Require `expectedVersion` and the draft revision ID.
2. Revalidate publication completeness.
3. Insert the correct typed Human publication event with actor tenant/object IDs and correlation ID.
4. Update the paired `published_revision_id` and `published_event_id` in the same transaction.
5. Increment `row_version`.

### Restore

Restoring history creates a new draft copied from a historical revision. It never points the active draft directly at history and never mutates history.

### Unpublish/archive

- Unpublish clears the published pointer pair through a concurrency-safe root update and keeps history.
- Archive marks the stable root archived and removes it from public projection/catalogs as applicable.
- Ordinary physical deletion is prohibited.

### Reorder

Contact, Department, and per-Department Service order is owned by typed catalogs. Reordering creates and publishes a new catalog revision; it does not rewrite child `display_order` history in place.

## Content invariants

- Canonical Department slugs remain `it-solutions`, `marketing`, and `event-coordination` unless a separate approved migration changes them.
- Public route keys remain `it`, `marketing`, and `event-planning` and are not editable.
- Public Department order remains IT → Marketing → Events unless explicitly changed by a new decision.
- Service slugs are lowercase kebab-case and unique per Department.
- Public projections never fall back to hardcoded business content at runtime.
- Home block kinds, contact types, URL schemes, maximum lengths, revision/event checksums, and D-20 SQLSTATE `ASQ01` behavior remain enforced.
- Internal writes use normalized plain text and approved typed fields; no arbitrary HTML.

## Concurrency and errors

- Missing `expectedVersion`: `400` validation Problem Details.
- Stale version: `409` with a stable error code.
- Immutable-history mutation: classify PostgreSQL SQLSTATE `ASQ01`; never match error text.
- Unknown/archived root or mismatched revision/root: `404` or `409` as appropriate without leaking cross-scope details.

## Acceptance criteria

- Global Administrator and CEO can create a new draft from current content.
- Two editors cannot silently overwrite one another.
- Published content remains unchanged until an explicit publish succeeds.
- Public GET responses reflect the newly published revision and never the draft.
- Every publish is attributable to the authenticated actor and correlation ID.
- Historical revisions/publication events reject UPDATE and DELETE in PostgreSQL tests.
- Employee and Head receive no content-management access.
- Production content writes return `503` until the authentication/infrastructure owner registers the reviewed audit-readiness adapter.
- Stored-XSS, unsafe URL, mass-assignment, stale-write, draft-cache-leak, and immutable-history negative tests pass as specified in [TESTING.md](TESTING.md).
