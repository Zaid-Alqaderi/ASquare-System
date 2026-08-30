# Internal system contract (D-20)

Minimum future capabilities for business content management on the **separate internal deployment** (**D-13**). **Not implemented in WP14C.**

## Boundary

- Public Host: read-only GET; submission POST fail-closed
- Internal Host: authenticated content mutations; no hidden public routes
- Direct production DB editing is emergency-only
- Content roles separate from **D-18** submission roles
- Careers CMS authoring is **outside** initial WP14 (see [`DATA_MODEL_PROPOSAL.md`](DATA_MODEL_PROPOSAL.md))

## Append-only editing workflow

Follow the singular lifecycle in [`DATA_MODEL_PROPOSAL.md`](DATA_MODEL_PROPOSAL.md):

- Save → insert new immutable revision + move `active_draft_revision_id` via aggregate-scoped composite FK
- Publish → insert typed `*_publication_events` row (`Human` + Entra tenant/object ID) → set paired `published_revision_id` + `published_event_id`
- Never mutate an existing revision (including active draft)
- Restore → new draft revision from history
- Archive/unpublish → root pointer updates only
- Reorder contacts/departments/services → new **catalog** revisions (contact catalog is sole contact order authority)

## Authentication and content roles

Entra ID (**D-16**). Roles map from immutable Entra tenant/group/object IDs.

| Role                  | Can                                                          | Cannot                                        |
| --------------------- | ------------------------------------------------------------ | --------------------------------------------- |
| Content Editor        | Create drafts via new revisions                              | Publish; administer identity                  |
| Content Publisher     | Publish/unpublish/archive; reorder via new catalog revisions | Self-assign roles                             |
| Content Administrator | All content domains + approved content configuration         | Identity/role administration; self-assignment |
| Content Auditor       | Read history/audit                                           | Mutate                                        |

### Role assignment security

1. Content Administrator is not an identity administrator.
2. Membership controlled by designated Entra identity administrators **outside** the content application.
3. No in-app self-assignment or self-elevation.
4. Application cannot add the current user to privileged groups.
5. Role changes require independent authorization.
6. Every observed assignment change is audited (see Entra ingestion below).
7. Break-glass is separate, time-bounded, audited.
8. D-18 submission roles remain separate.

## Entra assignment audit acquisition (locked)

**Path:** Microsoft Entra AuditLogs → tenant diagnostic setting → dedicated Azure Event Hub → private internal audit-ingestion worker.

### Worker behavior

1. Consumes Event Hub events for relevant group-membership / content-role assignment operations.
2. Deduplicates on immutable **tenant ID + audit event ID**.
3. Persists append-only `entra_role_assignment_audit_events` with:
   - tenant ID
   - event ID
   - event timestamp
   - actor object ID / type
   - target object ID / type
   - group / role object ID
   - operation
   - old/new membership where supplied
   - result / status
   - correlation ID
   - raw-event checksum
   - ingestion timestamp
4. Checkpointed **at-least-once** delivery.
5. Poison events → dead-letter path.
6. Gap reconciliation via bounded Microsoft Graph AuditLogs queries using a persisted watermark.
7. Ingestion is append-only.

### Readiness (fail closed for internal content mutation/publication)

Content-role readiness fails closed if:

- required diagnostic export is not configured;
- ingestion is unhealthy beyond the approved freshness threshold;
- an unresolved sequence/watermark gap exists.

The **public website remains independent**; this gate applies to **internal** content mutation/publication only.

Entra remains authoritative for group membership. The application cannot modify privileged group membership.

Managed identity Graph application permission for gap reconciliation is locked as `AuditLog.Read.All`, granted least-privilege via staging-finalized admin consent on the dedicated audit-ingestion identity. Event Hub consumer uses the worker’s managed identity with data-plane receive rights on the dedicated hub only. No secrets are invented in this document; client secrets are not used for this path.

## Domain operations (WP14)

### Company / Home / values / contact

Typed revisions only; Home block kinds allowlisted; Mission block authoritative; contacts email + Instagram URL only; public contact order from published **contact catalog**.

### Departments / features / services / catalogs

`public_route_key` stable on department root (non-editable). Leadership paragraph PG-managed; chrome FE-owned. Catalog publication for department order and per-department service order.

### Careers

No internal Career CMS in initial WP14.

### Legal

Static FE `/privacy` and `/terms-and-conditions`; no legal API; D-15 backend publishing deferred.

## Non-goals

Portfolio UI/media launch, meeting-booking backend, unrestricted CMS, in-app Entra group management, Careers CMS in WP14, routine force baseline overwrite.
