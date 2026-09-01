# Internal-System Decisions

Status vocabulary:

- **Locked** — approved in this conversation or inherited from a locked upstream architecture record.
- **Provisional** — implementation default that may be changed through an explicit decision before its work package begins.
- **External** — owned by another person/system and must not be invented here.

| ID | Status | Decision |
| --- | --- | --- |
| INT-01 | Locked | The backend uses ASP.NET Core/.NET 10, PostgreSQL, EF Core/Npgsql, and modular-monolith boundaries. |
| INT-02 | Locked | Authentication is owned by another contributor. This project consumes authenticated actor data and owns authorization enforcement. |
| INT-03 | Locked | The Public Website Backend and Internal System Backend are independent backends in separate repositories, deployments, code ownership boundaries, and databases. The Internal Backend accesses website-owned content, careers, services, and submissions only through authenticated HTTP APIs exposed by the Website Backend; it never references Website Backend modules or connects to the website database. This owner decision is stricter than the sharing option permitted by upstream D-13. |
| INT-04 | Locked | Global Administrator and CEO may manage website content. CEO and the Head of the owning Department may manage career opportunities and services; Global Administrator cannot. |
| INT-05 | Locked | CEO and the five Administration Committee members may view career applications and service requests. Only CEO may change status, approve/reject/progress, assign, or add an internal note. |
| INT-06 | Locked | All four business roles may use chat, but only conversation members may read or send in a conversation. |
| INT-07 | Locked | Chat supports Direct and custom Group conversations. Any active employee may create either; Direct membership is immutable and Group membership is owner/admin managed. Automatic General/Department/Administration rooms are out of scope. |
| INT-08 | Locked | Chat membership is explicit and conversation-scoped. Removing/deactivating a member revokes future access while preserving history. |
| INT-09 | Locked | PostgreSQL is canonical. The existing SQLite spool is not a business datastore or chat store. |
| INT-10 | Locked | Existing WP13 upload types and limits are preserved: one CV (`.pdf`/`.docx`) up to 10 MB; service requests allow up to five approved files, 20 MB each and 50 MB total. |
| INT-11 | Locked | Existing public routes, DTOs, cache behavior, submission controls, and D-15/D-19/D-20 invariants must not regress. INT-19 governs the Internal System role/workflow surface. |
| INT-12 | Locked | Internal API responses use Problem Details and `Cache-Control: no-store`; files are streamed through authorized endpoints without Blob URLs or SAS exposure. |
| INT-13 | Provisional | REST persists chat commands/history and SignalR publishes server-to-client events after commit; clients recover missed events through REST. |
| INT-14 | Locked | Chat messages support text or File Repository attachments, 4,000-character maximum bodies, idempotent client IDs, sender edit/delete within 15 minutes, soft tombstones, and per-member last-read sequence tracking. |
| INT-15 | Provisional | Career opportunity authoring extends the existing mutable root with optimistic concurrency and append-only audit events rather than introducing a full D-20 revision tree in the first slice. |
| INT-16 | External | Exact authentication scheme, claim names, tenant/group IDs, and production authorization-policy wiring come from the authentication owner. |
| INT-17 | External | Production domain, Azure resources, Blob account/container names, Defender scan integration, and deployment instance count require environment evidence. |
| INT-18 | Locked | The Website Backend owns public website content, career opportunities, services, public submissions, their publication/workflow state, and related files. The Internal Backend owns employee-facing authorization orchestration, staff-directory projection, chat, and internal-only operational data. The Internal Backend consumes the committed Website public API for reads and the protected Website integration API for content/career/service management and submission inbox/workflow operations; it never copies Website persistence. |
| INT-19 | Locked | The user-provided Requirements and System Internal Data Model documents dated 2026-09-01 are the current Internal System product baseline. They supersede conflicting internal feature-pack assumptions (including the D-18 reviewer/decision-manager launch model and automatic chat rooms) while upstream public Website decisions remain immutable. |

## Interpretation rules

- The product labels “add careers” and “add services” mean create, edit, publish/open, close/unpublish, and archive within the authorized module. Physical deletion is excluded.
- “View submitted” includes list, detail, security-safe file access, and history visibility for the CEO/Administration Committee. Status/approval mutation is CEO-only and is never implied by feature visibility.
- Business roles are coarse product roles. Administration Committee membership is a separate read-only submission attribute.
- No business role is an identity administrator, storage administrator, or unrestricted database administrator.
