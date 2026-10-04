# D-034 — Write Ownership per Table and the File Pipeline

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Shared foundation (migration maintainer)
- Related: [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-014](D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md), [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md), [D-028](D-028-IDENTITY-VS-ORGANIZATION.md), [D-030](D-030-CHAT-MODULE-RATIFICATION.md), [D-031](D-031-WEBSITE-CMS-RATIFICATION.md), [D-032](D-032-WEBSITE-SUBMISSIONS-RATIFICATION.md); evidence in `phase-0/WRITE_OWNERSHIP_MATRIX.md`
- Decision label in the Phase 0 brief: **D4**

## Context

AGENTS.md §5 requires exactly one write-owning module per table. The Phase 0 trace of every write path (108 tables) found 7 tables with a launch-time violation: six Organization tables written directly by EmploymentPortal's command service, and `stored_file_objects` written by two paths (Chat's `StoredFileObjectLifecycle` and FilesRepository's `IStoredFileObjectService`). No writer fell outside the owners below. The file pipeline is also not launchable: in Production the local file store is refused, `IFileScanner` is fail-closed, Submissions registers `UnconfiguredMalwareScanner`, and the two scan-status enums disagree (`Infected` versus `Malicious`).

## Decision

| Table set | Launch write owner | Target owner after launch |
|---|---|---|
| `employees`, `roles`, `employee_role_assignments`, department memberships, `employee_status_history`, `employment_change_sets` | **Organization.** EmploymentPortal calls Organization's application services and writes no tables itself. *(Pre-launch)* | Same |
| Identity credential, session, MFA and worker tables | Identity *(pre-launch)* | Same |
| `services*` | The existing `ServiceManagementCommandHandler` is the single writer. The Cms seeder is development-only. | A Services module with its own Application and Api layers. The handler moves out of Submissions and the controller out of Organization. |
| Content tables and `*_publication_events` | **Website.Cms** writes; Website.Content reads | Website.Content owns both, with Cms merged in |
| Career openings | Careers (read-only at launch) | Careers, with the management workflow Draft → Published → Closed → Archived, scoped to HeadOfDepartment and CEO |
| `cv_files`, `service_request_attachments` | Submissions | FileStorage's `stored_file_objects`; Submissions keeps references |
| `stored_file_objects` | FileStorage, **one writer**. `StoredFileObjectLifecycle` moves out of BuildingBlocks. *(Pre-launch)* | Same |
| `notification_outbox` | Submissions. Chat keeps enqueueing into it. | A new `BuildingBlocks.Notifications` with a handler registry; no hard-coded types. |
| `shared_audit_events` | SharedAudit. All "who did what" audit goes through `ISharedAuditEventWriter`. Domain history tables stay. | Same |

Tables that D4 does not list (Calendar, Meeting Details, Profiles, Tasks, Vendors, Files Repository, Chat, the Submissions request/booking tables, `departments`, `organizational_groups`, `employee_job_assignments`) keep the owner named by their module's ratified decision.

**File pipeline (pre-launch; a launch blocker because the public site takes uploads on day one):**

- One `IFileObjectStore`, **local `/storage` implementation only**. The Azure Blob implementation is deleted because Azure is removed from the project.
- One `IFileScanner`, backed by Chat's ClamAV implementation and talking to `clamd` over TCP.
- Submissions uses that scanner. `UnconfiguredMalwareScanner` is deleted.
- One scan-status enum using `Malicious`. `Infected` is removed, and any stored `Infected` values are migrated.

**Persistence layout:** [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md) stands. Its split between local and central logic is intentional. Only the empty Infrastructure projects are deleted (after launch; code-only).

## Consequences

- EmploymentPortal's `DatabaseEmploymentPortalCommandService` must be reduced to calls into Organization application services (`Organization.Application` today holds only the service-management access rules and the organizational-group membership contract, so the employment command contracts do not exist yet). The seeders and `DatabaseCompanyWorkforceBootstrapService` write Organization tables too and must move behind the same contracts or stay operator-only (D-038).
- `IStoredFileObjectLifecycle` and `IStoredFileObjectService` collapse into one FileStorage writer; the duplicate mapping and the phantom `StoredFileObjectEntity` go with them.
- The local `/storage` store must be allowed in Production (today only Development/Testing may use it); it is a Render persistent disk, pinning the Host to one instance (D-038). `IFileObjectStore` remains so an S3 implementation can be added later.
- Two D4 wording points recorded from the trace: the seeder that writes `services*` is `ServicesDevelopmentSeeder` (in Submissions.Infrastructure), not the Cms seeder; and `content_authorization_audit_events` is a Cms-owned domain audit table next to `shared_audit_events`.
- Post-launch items (not in scope now): Services module split, Cms→Content merge, outbox move to BuildingBlocks, Submissions file metadata to `stored_file_objects`.

## Implementing phase

**Pre-launch:** Organization/EmploymentPortal write split, Identity tables, `stored_file_objects` single writer, and the whole file pipeline. **Post-launch:** the "target owner" column.

## Docs amended

`docs/internal-system/MODULE_OWNERSHIP.md` (ownership table replaced with both owners), `docs/internal-system/README.md`.
