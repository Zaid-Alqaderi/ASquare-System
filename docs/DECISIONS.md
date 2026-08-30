# Internal-System Decisions

Status vocabulary:

- **Locked** — approved in this conversation or inherited from a locked upstream architecture record.
- **Provisional** — implementation default that may be changed through an explicit decision before its work package begins.
- **External** — owned by another person/system and must not be invented here.

| ID | Status | Decision |
| --- | --- | --- |
| INT-01 | Locked | The backend uses ASP.NET Core/.NET 10, PostgreSQL, EF Core/Npgsql, and modular-monolith boundaries. |
| INT-02 | Locked | Authentication is owned by another contributor. This project consumes authenticated actor data and owns authorization enforcement. |
| INT-03 | Locked | The Public and Internal API use separate Host/deployment/auth boundaries while sharing domain/application modules and PostgreSQL, as required by upstream D-13. |
| INT-04 | Locked | Administration and CEO may manage website content, career opportunities, and services. |
| INT-05 | Locked | Head, Administration, and CEO may access career-application and service-request inboxes; Employee may not. Department scope still applies. |
| INT-06 | Locked | All four business roles may use chat, but only conversation members may read or send in a conversation. |
| INT-07 | Locked | Chat includes direct conversations, one conversation per Department, one Administration conversation containing Administration users plus CEO, and one General conversation. |
| INT-08 | Locked | Administration users and CEO are automatically included in every Department conversation. |
| INT-09 | Locked | PostgreSQL is canonical. The existing SQLite spool is not a business datastore or chat store. |
| INT-10 | Locked | Existing WP13 upload types and limits are preserved: one CV (`.pdf`/`.docx`) up to 10 MB; service requests allow up to five approved files, 20 MB each and 50 MB total. |
| INT-11 | Locked | Existing public routes, DTOs, cache behavior, submission controls, and D-15/D-18/D-19/D-20 invariants must not regress. |
| INT-12 | Locked | Internal API responses use Problem Details and `Cache-Control: no-store`; files are streamed through authorized endpoints without Blob URLs or SAS exposure. |
| INT-13 | Provisional | REST persists chat commands and history; SignalR is used for server-to-client realtime events after transaction commit. |
| INT-14 | Provisional | Chat MVP is text-only with a 4,000-character maximum, idempotent client message IDs, soft deletion, optional editing, and last-read sequence tracking. |
| INT-15 | Provisional | Career opportunity authoring extends the existing mutable root with optimistic concurrency and append-only audit events rather than introducing a full D-20 revision tree in the first slice. |
| INT-16 | External | Exact authentication scheme, claim names, tenant/group IDs, and production authorization-policy wiring come from the authentication owner. |
| INT-17 | External | Production domain, Azure resources, Blob account/container names, Defender scan integration, and deployment instance count require environment evidence. |

## Interpretation rules

- The product labels “add careers” and “add services” mean create, edit, publish/open, close/unpublish, and archive within the authorized module. Physical deletion is excluded.
- “View submitted” includes list, detail, security-safe file access, status/history visibility, and only those transitions separately authorized by the D-18 capability model. Feature visibility alone does not grant every transition.
- Business roles are coarse product roles. Submission workflow capability roles and Department mappings remain finer-grained controls.
- No business role is an identity administrator, storage administrator, or unrestricted database administrator.
