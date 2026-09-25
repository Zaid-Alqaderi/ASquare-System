# Phase 0 — Write-Ownership Matrix

- Status: **Evidence for Phase 1.** No code was changed to produce it.
- Measured: 2026-09-25 at `4eeb5e6`. Source scope: every `*.cs` under `src/` except `Migrations/` (tests excluded).
- Launch write owner and target owner come from decision D4 ([D-034](../decisions/D-034-WRITE-OWNERSHIP-PER-TABLE.md)). For tables D4 does not mention, the owner is the mapping module named in the ratified module decision (D-008 … D-016), unchanged before and after launch.

## 1. Method and limits

- Tables: the 108 tables in `InternalSystemDbContextModelSnapshot` (`dotnet ef migrations has-pending-model-changes` confirms the snapshot equals the model). The mapping module is the namespace of the entity type.
- Write paths: `Add`, `AddRange`, `Remove`, `Update`, `ExecuteUpdate*`, `ExecuteDelete*`, `Set<T>().Add`, `db.Add(x)`, raw SQL, `SaveChanges` sites, and seeders. Line numbers are those of the call that adds or bulk-updates the table's rows.
- **Update-in-place through a tracked entity has no `Update` call**, so it is only listed where I traced it by hand (Website.Cms publish paths, Chat and stored-file scan results). For a table owned by the same module that adds its rows, assume the same file also updates them.
- Raw SQL: the only raw SQL in `src/` is `pg_try_advisory_xact_lock` in `DatabaseCompanyWorkforceBootstrapService.cs:136` (a lock, no table write) and the DDL in `Bootstrap.Cli/Program.cs` (`CREATE`/`DROP DATABASE` for `reset`/`restore`, Development-only). No raw SQL writes any table listed here.
- The 20 tables with no code writer are seeded by `InsertData` in a migration (`departments`, `roles`, `organizational_groups`, `meeting_types`, `legal_documents`, `portfolio_items`, the catalog tables) or are populated by no shipped code path yet (`identity_machine_client_scopes`, the `*_catalog_*` publication tables, `content_baseline_applications`). Migration-seeded rows are not counted as a writer.
- Central Persistence (`src/Infrastructure/A.Square.InternalSystem.Persistence`) hosts command services for seven modules (D-016 consequence). Their writer is the *module* named in the "writers" column, not "Persistence".
- **Dev-only** = runs only under `IsDevelopment()` (`DevelopmentSeeding.SeedAsync`, `Program.cs:62`) or is an operator tool that refuses non-Development (`Bootstrap.Cli`). These are listed separately and are not counted as launch violations.

## 2. Result

**Violations at launch: 7 tables**, from two causes:

1. **EmploymentPortal writes Organization's tables directly** (6 tables: `employees`, `employee_role_assignments`, `employee_department_memberships`, `employee_status_history`, `employment_change_sets`, `employee_job_assignments`). Source: `DatabaseEmploymentPortalCommandService.cs` (over 2 700 lines, about 30 `Add` call sites). D4 requires it to call Organization's application services.
2. **`stored_file_objects` has two writers** (1 table): Chat through `StoredFileObjectLifecycle` (`src/BuildingBlocks/A.Square.InternalSystem.FileStorage.Persistence.Configuration/StoredFileObjectLifecycle.cs:33`) and FilesRepository through `DatabaseStoredFileObjectService.cs:21`. D4 requires one writer and moves the lifecycle out of BuildingBlocks.

**Writers not covered by D4: none.** Every writer of a table it does not own maps to a D4 row or a D1/D2 statement (Cms → content tables, Chat → outbox, `ServiceManagementCommandHandler` → `services*`). Two D4 wording mismatches worth knowing:

- D4 says "the Cms seeder is development-only" for `services*`. The seeder that actually writes `services*` is `ServicesDevelopmentSeeder` in `Website.Submissions.Infrastructure/ServiceManagement/Seeding/`; the Cms seeder (`WebsitePublishedContentDevelopmentSeeder`) writes content tables only. Both are dev-only, so the conclusion stands.
- `content_authorization_audit_events` (owned by Cms per D2) is a second audit mechanism beside `shared_audit_events`. D4 keeps "domain history tables" separate, so this is consistent, but new who-did-what events (D1, D6) must go through `ISharedAuditEventWriter`.

**Dev-only breaches of D1** (fix pre-launch; not a launch runtime violation): the Identity seeder and the Host `DevelopmentSeeding` write Organization tables (`employees`, `employee_role_assignments`, `employee_identity_links`) directly. D1: Identity's seeder must go through Organization's application services.

**Stop-condition finding: consumers of `employee_identity_links` outside the Identity bridge exist.** See §5. Per D1's exception the table is kept.

## 3. Matrix

Legend: "(dev-only)" = development seeder or operator tool; "central Persistence" = implemented in `src/Infrastructure/A.Square.InternalSystem.Persistence`. Verdict text in the last column explains every non-plain "N".

### Organization (11 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `departments` | Organization | Organization | Organization | — | N (no code writer; rows come only from migration seed data, if any) |
| `employee_department_memberships` | Organization | Organization | Organization | Bootstrap.Cli `company-workforce` (operator tool, D-011) **(dev-only)** — `DatabaseCompanyWorkforceBootstrapService.cs`:326<br>EmploymentPortal (impl in central Persistence) — `DatabaseEmploymentPortalCommandService.cs`:186,666,910,1668 | **Y** — EmploymentPortal writes directly; D4 requires it to call Organization application services |
| `employee_identity_links` | Organization | Organization | Organization | Host DevelopmentSeeding **(dev-only)** — `DevelopmentSeeding.cs`:126<br>Identity bridge (central Persistence) — `DatabaseEmployeeIdentityLinkRequestService.cs`:28<br>Identity dev seeder **(dev-only)** — `IdentityDevelopmentAdminSeeder.cs`:187 | N at launch runtime (dev-only breach: Identity/Host seeder writes Organization tables; D1 forbids) |
| `employee_job_assignments` | Organization | Organization | Organization | Bootstrap.Cli `company-workforce` (operator tool, D-011) **(dev-only)** — `DatabaseCompanyWorkforceBootstrapService.cs`:311<br>EmploymentPortal (impl in central Persistence) — `DatabaseEmploymentPortalCommandService.cs`:172,652,800,1654 | **Y** — EmploymentPortal writes directly; D4 requires it to call Organization application services |
| `employee_role_assignments` | Organization | Organization | Organization | Bootstrap.Cli `company-workforce` (operator tool, D-011) **(dev-only)** — `DatabaseCompanyWorkforceBootstrapService.cs`:348<br>EmploymentPortal (impl in central Persistence) — `DatabaseEmploymentPortalCommandService.cs`:207,687,938,1182,1688,1705<br>Identity dev seeder **(dev-only)** — `IdentityDevelopmentAdminSeeder.cs`:205 | **Y** — EmploymentPortal writes directly; D4 requires it to call Organization application services |
| `employee_status_history` | Organization | Organization | Organization | Bootstrap.Cli `company-workforce` (operator tool, D-011) **(dev-only)** — `DatabaseCompanyWorkforceBootstrapService.cs`:384<br>EmploymentPortal (impl in central Persistence) — `DatabaseEmploymentPortalCommandService.cs`:221,497,701,1851 | **Y** — EmploymentPortal writes directly; D4 requires it to call Organization application services |
| `employees` | Organization | Organization | Organization | Host DevelopmentSeeding **(dev-only)** — `DevelopmentSeeding.cs`:105<br>Bootstrap.Cli `company-workforce` (operator tool, D-011) **(dev-only)** — `DatabaseCompanyWorkforceBootstrapService.cs`:289<br>EmploymentPortal (impl in central Persistence) — `DatabaseEmploymentPortalCommandService.cs`:170,1774<br>Identity dev seeder **(dev-only)** — `IdentityDevelopmentAdminSeeder.cs`:165 | **Y** — EmploymentPortal writes directly; D4 requires it to call Organization application services |
| `employment_change_sets` | Organization | Organization | Organization | Bootstrap.Cli `company-workforce` (operator tool, D-011) **(dev-only)** — `DatabaseCompanyWorkforceBootstrapService.cs`:402<br>EmploymentPortal (impl in central Persistence) — `DatabaseEmploymentPortalCommandService.cs`:237,2070 | **Y** — EmploymentPortal writes directly; D4 requires it to call Organization application services |
| `organizational_group_memberships` | Organization | Organization | Organization | Bootstrap.Cli `company-workforce` (operator tool, D-011) **(dev-only)** — `DatabaseCompanyWorkforceBootstrapService.cs`:365<br>Organization (central Persistence) — `DatabaseOrganizationalGroupMembershipCommandService.cs`:44 | N |
| `organizational_groups` | Organization | Organization | Organization | — | N (no code writer; rows come only from migration seed data, if any) |
| `roles` | Organization | Organization | Organization | — | N (no code writer; rows come only from migration seed data, if any) |

### Identity (18 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `identity_employee_activations` | Identity | Identity | Identity | Identity — `IdentityStores.cs`:54,91 | N |
| `identity_employee_credentials` | Identity | Identity | Identity | Identity dev seeder **(dev-only)** — `IdentityDevelopmentAdminSeeder.cs`:85,97,101<br>Identity dev seeder **(dev-only)** — `IdentityEmployeeSeeder.cs`:42<br>Identity — `IdentityStores.cs`:16 | N |
| `identity_employee_roles` | Identity | Identity (dropped pre-launch, D1) | — (removed) | Host DevelopmentSeeding **(dev-only)** — `DevelopmentSeeding.cs`:94<br>Identity dev seeder **(dev-only)** — `IdentityDevelopmentAdminSeeder.cs`:149<br>Identity — `AuthorizationAndMachineStores.cs`:26 | N |
| `identity_employee_sessions` | Identity | Identity | Identity | Identity — `IdentityStores.cs`:30 | N |
| `identity_employees` | Identity | Identity (dropped pre-launch, D1) | — (removed) | Identity dev seeder **(dev-only)** — `IdentityDevelopmentAdminSeeder.cs`:84<br>Identity dev seeder **(dev-only)** — `IdentityEmployeeSeeder.cs`:41<br>Identity — `EmployeeStore.cs`:12,26 | N |
| `identity_machine_client_credentials` | Identity | Identity | Identity | Identity BFF client seeder (dev) **(dev-only)** — `IdentityWebsiteBffMachineClientSeeder.cs`:48,81<br>Identity — `AuthorizationAndMachineStores.cs`:57,63 | N |
| `identity_machine_client_scopes` | Identity | Identity | Identity | — | N (no code writer; rows come only from migration seed data, if any) |
| `identity_machine_clients` | Identity | Identity | Identity | Identity BFF client seeder (dev) **(dev-only)** — `IdentityWebsiteBffMachineClientSeeder.cs`:39 | N (dev-only writers; no runtime writer) |
| `identity_mfa_challenges` | Identity | Identity | Identity | Identity — `IdentityStores.cs`:212,238 | N |
| `identity_mfa_enrollment_tokens` | Identity | Identity | Identity | Identity — `IdentityStores.cs`:105,132 | N |
| `identity_mfa_enrollments` | Identity | Identity | Identity | Identity — `IdentityStores.cs`:192 | N |
| `identity_mfa_methods` | Identity | Identity | Identity | Identity dev seeder **(dev-only)** — `IdentityDevelopmentAdminSeeder.cs`:121<br>Identity — `IdentityStores.cs`:201 | N |
| `identity_password_reset_tokens` | Identity | Identity | Identity | Identity — `IdentityStores.cs`:146,178 | N |
| `identity_permissions` | Identity | Identity (dropped pre-launch, D1) | — (removed) | Host DevelopmentSeeding **(dev-only)** — `DevelopmentSeeding.cs`:57 | N (dev-only writers; no runtime writer) |
| `identity_recovery_codes` | Identity | Identity | Identity | Identity — `IdentityStores.cs`:250 | N |
| `identity_role_permissions` | Identity | Identity (dropped pre-launch, D1) | — (removed) | Host DevelopmentSeeding **(dev-only)** — `DevelopmentSeeding.cs`:83 | N (dev-only writers; no runtime writer) |
| `identity_roles` | Identity | Identity (dropped pre-launch, D1) | — (removed) | Identity dev seeder **(dev-only)** — `IdentityDevelopmentAdminSeeder.cs`:135<br>Host DevelopmentSeeding **(dev-only)** — `DevelopmentSeeding.cs`:70 | N (dev-only writers; no runtime writer) |
| `identity_workers` | Identity | Identity | Identity | Identity worker seeder (dev) **(dev-only)** — `IdentityWorkerSeeder.cs`:63<br>Identity — `WorkerStore.cs`:12 | N |

### SharedAudit (1 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `shared_audit_events` | SharedAudit | SharedAudit | SharedAudit | SharedAudit — `SharedAuditEventWriter.cs`:72 | N |

### Profiles (1 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `employee_profiles` | Profiles | Profiles | Profiles | Profiles provisioning (central Persistence) — `DatabaseEmployeeProfileProvisioningService.cs`:26 | N |

### Calendar (3 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `calendar_entries` | Calendar | Calendar | Calendar | Calendar (central Persistence) — `DatabaseCalendarCommandService.cs`:99 | N |
| `calendar_entry_participants` | Calendar | Calendar | Calendar | Calendar (central Persistence) — `DatabaseCalendarCommandService.cs`:108,118,529,544 | N |
| `calendar_external_participants` | Calendar | Calendar | Calendar | Calendar (central Persistence) — `DatabaseCalendarCommandService.cs`:129,585,616 | N |

### MeetingDetails (4 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `meeting_action_items` | MeetingDetails | MeetingDetails | MeetingDetails | MeetingDetails (central Persistence) — `DatabaseMeetingDetailsCommandService.cs`:430,466 | N |
| `meeting_decisions` | MeetingDetails | MeetingDetails | MeetingDetails | MeetingDetails (central Persistence) — `DatabaseMeetingDetailsCommandService.cs`:407,455 | N |
| `meeting_details` | MeetingDetails | MeetingDetails | MeetingDetails | MeetingDetails (central Persistence) — `DatabaseMeetingDetailsCommandService.cs`:133 | N |
| `meeting_discussion_points` | MeetingDetails | MeetingDetails | MeetingDetails | MeetingDetails (central Persistence) — `DatabaseMeetingDetailsCommandService.cs`:385,445 | N |

### TaskManagement (3 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `task_assignment_status_history` | TaskManagement | TaskManagement | TaskManagement | TaskManagement (central Persistence) — `DatabaseTaskManagementCommandService.cs`:793,1060 | N |
| `task_assignments` | TaskManagement | TaskManagement | TaskManagement | TaskManagement (central Persistence) — `DatabaseTaskManagementCommandService.cs`:231,780 | N |
| `tasks` | TaskManagement | TaskManagement | TaskManagement | TaskManagement (central Persistence) — `DatabaseTaskManagementCommandService.cs`:234 | N |

### VendorDirectory (4 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `vendor_contacts` | VendorDirectory | VendorDirectory | VendorDirectory | VendorDirectory (central Persistence) — `DatabaseVendorDirectoryCommandService.cs`:388 | N |
| `vendor_links` | VendorDirectory | VendorDirectory | VendorDirectory | VendorDirectory (central Persistence) — `DatabaseVendorDirectoryCommandService.cs`:481 | N |
| `vendor_service_offerings` | VendorDirectory | VendorDirectory | VendorDirectory | VendorDirectory (central Persistence) — `DatabaseVendorDirectoryCommandService.cs`:436 | N |
| `vendors` | VendorDirectory | VendorDirectory | VendorDirectory | VendorDirectory (central Persistence) — `DatabaseVendorDirectoryCommandService.cs`:80 | N |

### FileStorage (1 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `stored_file_objects` | FileStorage | FileStorage (one writer; lifecycle moves out of BuildingBlocks) | FileStorage | FileStorage service (central Persistence; called by FilesRepository) — `DatabaseStoredFileObjectService.cs`:21<br>FileStorage lifecycle (BuildingBlocks; called by Chat) — `StoredFileObjectLifecycle.cs`:33 | **Y** — two writers (Chat via `StoredFileObjectLifecycle`, FilesRepository via `IStoredFileObjectService`); D4 requires one |

### FilesRepository (3 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `repository_file_access_audit_events` | FilesRepository | FilesRepository | FilesRepository | DatabaseFilesRepositoryQueryService.cs — `DatabaseFilesRepositoryQueryService.cs`:206 | N |
| `repository_file_versions` | FilesRepository | FilesRepository | FilesRepository | FilesRepository (central Persistence) — `DatabaseFilesRepositoryCommandService.cs`:407,599 | N |
| `repository_files` | FilesRepository | FilesRepository | FilesRepository | FilesRepository (central Persistence) — `DatabaseFilesRepositoryCommandService.cs`:600 | N |

### Chat (5 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `chat_attachments` | Chat | Chat | Chat | Chat — `ChatAttachmentStorage.cs`:126,319<br>Chat — `ChatAttachmentReconciliation.cs`:63,98 | N |
| `chat_conversation_members` | Chat | Chat | Chat | Chat — `EfChatRepository.cs`:234,242,345,718,1214 | N |
| `chat_conversations` | Chat | Chat | Chat | Chat — `EfChatRepository.cs`:250,358 | N |
| `chat_message_events` | Chat | Chat | Chat | Chat — `EfChatRepository.cs`:252,360,489,722,816,877,955,1009… | N |
| `chat_messages` | Chat | Chat | Chat | Chat — `EfChatRepository.cs`:488 | N |

### Services (7 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `service_catalog_entries` | Services | `ServiceManagementCommandHandler` (single writer) | Services module (own Application + Api) | Submissions.Infrastructure `ServicesDevelopmentSeeder` **(dev-only)** — `ServicesDevelopmentSeeder.cs`:82<br>Website.Submissions `ServiceManagementCommandHandler` — `ServiceManagementCommandHandler.cs`:486 | N |
| `service_catalog_publication_events` | Services | `ServiceManagementCommandHandler` (single writer) | Services module (own Application + Api) | Submissions.Infrastructure `ServicesDevelopmentSeeder` **(dev-only)** — `ServicesDevelopmentSeeder.cs`:89<br>Website.Submissions `ServiceManagementCommandHandler` — `ServiceManagementCommandHandler.cs`:561 | N |
| `service_catalog_revisions` | Services | `ServiceManagementCommandHandler` (single writer) | Services module (own Application + Api) | Submissions.Infrastructure `ServicesDevelopmentSeeder` **(dev-only)** — `ServicesDevelopmentSeeder.cs`:81<br>Website.Submissions `ServiceManagementCommandHandler` — `ServiceManagementCommandHandler.cs`:485 | N |
| `service_catalogs` | Services | `ServiceManagementCommandHandler` (single writer) | Services module (own Application + Api) | Submissions.Infrastructure `ServicesDevelopmentSeeder` **(dev-only)** — `ServicesDevelopmentSeeder.cs`:52<br>Website.Submissions `ServiceManagementCommandHandler` — `ServiceManagementCommandHandler.cs`:482 | N |
| `service_publication_events` | Services | `ServiceManagementCommandHandler` (single writer) | Services module (own Application + Api) | Submissions.Infrastructure `ServicesDevelopmentSeeder` **(dev-only)** — `ServicesDevelopmentSeeder.cs`:71<br>Website.Submissions `ServiceManagementCommandHandler` — `ServiceManagementCommandHandler.cs`:226 | N |
| `service_revisions` | Services | `ServiceManagementCommandHandler` (single writer) | Services module (own Application + Api) | Submissions.Infrastructure `ServicesDevelopmentSeeder` **(dev-only)** — `ServicesDevelopmentSeeder.cs`:64<br>Website.Submissions `ServiceManagementCommandHandler` — `ServiceManagementCommandHandler.cs`:91,166,363 | N |
| `services` | Services | `ServiceManagementCommandHandler` (single writer) | Services module (own Application + Api) | Submissions.Infrastructure `ServicesDevelopmentSeeder` **(dev-only)** — `ServicesDevelopmentSeeder.cs`:44<br>Website.Submissions `ServiceManagementCommandHandler` — `ServiceManagementCommandHandler.cs`:90 | N |

### Website.Content (26 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `company_profile` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:69<br>Website.Cms — `WebsiteCmsStore.cs`:278 | N |
| `company_profile_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:102<br>Website.Cms — `WebsiteCmsStore.cs`:114,197,1263 | N |
| `company_value_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:104<br>Website.Cms — `WebsiteCmsStore.cs`:200,1534 | N |
| `contact_catalog_entries` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `contact_catalog_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `contact_catalogs` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `contact_channel_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:134,142<br>Website.Cms — `WebsiteCmsStore.cs`:704,787 | N |
| `contact_channels` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:120,127<br>Website.Cms — `WebsiteCmsStore.cs`:854 | N |
| `contact_page_content` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:93<br>Website.Cms — `WebsiteCmsStore.cs`:649 | N |
| `contact_page_content_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:190<br>Website.Cms — `WebsiteCmsStore.cs`:574,1395 | N |
| `contact_page_section_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:192<br>Website.Cms — `WebsiteCmsStore.cs`:578,1398 | N |
| `department_catalog_entries` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `department_catalog_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `department_catalogs` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `department_feature_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:222<br>Website.Cms — `WebsiteCmsStore.cs`:1129,1565 | N |
| `department_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:220<br>Website.Cms — `WebsiteCmsStore.cs`:914,1037,1126 | N |
| `home_content_block_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:171<br>Website.Cms — `WebsiteCmsStore.cs`:416,1549 | N |
| `home_page_content` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:81<br>Website.Cms — `WebsiteCmsStore.cs`:483 | N |
| `home_page_content_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:169<br>Website.Cms — `WebsiteCmsStore.cs`:333,413,1330 | N |
| `legal_document_paragraph_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `legal_document_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `legal_document_section_revisions` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `legal_documents` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `portfolio_items` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `portfolio_media` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `website_departments` | Website.Content | Website.Cms (writes); Content reads | Website.Content (Cms merged in) | Website.Cms — `WebsiteCmsStore.cs`:1206 | N |

### Website.Cms (9 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `company_profile_publication_events` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:112<br>Website.Cms — `WebsiteCmsStore.cs`:254 | N |
| `contact_catalog_publication_events` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `contact_channel_publication_events` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:150,158<br>Website.Cms — `WebsiteCmsStore.cs`:836 | N |
| `contact_page_publication_events` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:200<br>Website.Cms — `WebsiteCmsStore.cs`:636 | N |
| `content_authorization_audit_events` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | Website.Cms — `WebsiteCmsStore.cs`:1585 | N |
| `content_baseline_applications` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `department_catalog_publication_events` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | — | N (no code writer; rows come only from migration seed data, if any) |
| `department_publication_events` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:230<br>Website.Cms — `WebsiteCmsStore.cs`:1189 | N |
| `home_page_publication_events` | Website.Cms | Website.Cms | Website.Content (Cms merged in) | Website.Cms dev seeder **(dev-only)** — `WebsitePublishedContentDevelopmentSeeder.cs`:179<br>Website.Cms — `WebsiteCmsStore.cs`:470 | N |

### Careers (2 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `career_opportunities` | Careers | Careers (read-only at launch) | Careers (Draft→Published→Closed→Archived; HoD + CEO) | Careers dev seeder **(dev-only)** — `CareersDevelopmentSeeder.cs`:27 | N (dev-only writers; no runtime writer) |
| `opportunity_skills` | Careers | Careers (read-only at launch) | Careers (Draft→Published→Closed→Archived; HoD + CEO) | Careers dev seeder **(dev-only)** — `CareersDevelopmentSeeder.cs`:28 | N (dev-only writers; no runtime writer) |

### Website.Submissions (10 tables)

| Table | Mapping module | Launch write owner (D4) | Target owner after launch (D4) | Modules that currently WRITE it (file:line) | Violation at launch? |
|---|---|---|---|---|---|
| `career_application_status_history` | Website.Submissions | Website.Submissions | Website.Submissions | Website.Submissions (scan worker) — `AttachmentScanBackgroundService.cs`:330 | N |
| `career_applications` | Website.Submissions | Website.Submissions | Website.Submissions | Website.Submissions — `AcceptCareerApplicationHandler.cs`:178 | N |
| `cv_files` | Website.Submissions | Submissions | FileStorage `stored_file_objects`; Submissions keeps references | Website.Submissions — `AcceptCareerApplicationHandler.cs`:179 | N |
| `meeting_booking_status_history` | Website.Submissions | Website.Submissions | Website.Submissions | Website.Submissions — `AcceptMeetingBookingHandler.cs`:158<br>Website.Submissions — `AcceptServiceRequestHandler.cs`:429 | N |
| `meeting_bookings` | Website.Submissions | Website.Submissions | Website.Submissions | Website.Submissions — `AcceptMeetingBookingHandler.cs`:157<br>Website.Submissions — `AcceptServiceRequestHandler.cs`:428 | N |
| `meeting_types` | Website.Submissions | Website.Submissions | Website.Submissions | — | N (no code writer; rows come only from migration seed data, if any) |
| `notification_outbox` | Website.Submissions | Submissions (Chat keeps enqueueing) | `BuildingBlocks.Notifications` (handler registry) | Outbox writer (central Persistence; called by Chat) — `EfNotificationOutboxWriter.cs`:16<br>Website.Submissions — `AcceptCareerApplicationHandler.cs`:191<br>Website.Submissions — `AcceptMeetingBookingHandler.cs`:159<br>Website.Submissions — `AcceptServiceRequestHandler.cs`:260<br>Website.Submissions (outbox worker) — `NotificationOutboxBackgroundService.cs`:133<br>Chat — `EfChatRepository.cs`:20 | N |
| `service_request_attachments` | Website.Submissions | Submissions | FileStorage `stored_file_objects`; Submissions keeps references | Website.Submissions — `AcceptServiceRequestHandler.cs`:230 | N |
| `service_request_status_history` | Website.Submissions | Website.Submissions | Website.Submissions | Website.Submissions — `AcceptServiceRequestHandler.cs`:235<br>Website.Submissions (scan worker) — `AttachmentScanBackgroundService.cs`:258 | N |
| `service_requests` | Website.Submissions | Website.Submissions | Website.Submissions | Website.Submissions — `AcceptServiceRequestHandler.cs`:227 | N |

## 4. Development-only seeders (write paths that do not run at launch)

| Seeder | File | Tables it writes |
|---|---|---|
| Host `DevelopmentSeeding.SeedChatUseAsync` | `src/A.Square.InternalSystem.Host/DevelopmentSeeding.cs:45-137` | `identity_permissions` (:57), `identity_roles` (:70), `identity_role_permissions` (:83), `identity_employee_roles` (:94), **`employees` (:105), `employee_identity_links` (:126)** |
| `IdentityEmployeeSeeder` | `Identity.Infrastructure/Persistence/Seeding/IdentityEmployeeSeeder.cs:41-42` | `identity_employees`, `identity_employee_credentials` |
| `IdentityDevelopmentAdminSeeder` | `…/Seeding/IdentityDevelopmentAdminSeeder.cs:84-205` | `identity_employees`, `identity_employee_credentials`, `identity_mfa_methods`, `identity_roles`, `identity_employee_roles`, **`employees` (:165), `employee_identity_links` (:187), `employee_role_assignments` (:205)** |
| `IdentityWorkerSeeder` | `…/Seeding/IdentityWorkerSeeder.cs:63` | `identity_workers` |
| `IdentityWebsiteBffMachineClientSeeder` | `…/Seeding/IdentityWebsiteBffMachineClientSeeder.cs:39-81` | `identity_machine_clients`, `identity_machine_client_credentials` |
| `WebsitePublishedContentDevelopmentSeeder` | `Website.Cms.Infrastructure/Persistence/Seeding/WebsitePublishedContentDevelopmentSeeder.cs:69-230` | company/home/contact/department content tables and their publication events |
| `ServicesDevelopmentSeeder` | `Website.Submissions.Infrastructure/ServiceManagement/Seeding/ServicesDevelopmentSeeder.cs:44-89` | all 7 `services*` tables |
| `CareersDevelopmentSeeder` | `Careers.Infrastructure/Persistence/Seeding/CareersDevelopmentSeeder.cs:27-28` | `career_opportunities`, `opportunity_skills` (so Careers has **no production writer**; "read-only at launch" is accurate) |
| `DatabaseCompanyWorkforceBootstrapService` (Bootstrap.Cli `company-workforce`) | `Persistence/DatabaseCompanyWorkforceBootstrapService.cs:289-402` | `employees`, `employee_job_assignments`, `employee_department_memberships`, `employee_role_assignments`, `organizational_group_memberships`, `employee_status_history`, `employment_change_sets`, `employee_profiles` (through provisioning) |
| `DatabaseCompanyIdentityLinkBootstrapService` (Bootstrap.Cli `identity-link`) | `Persistence/DatabaseCompanyIdentityLinkBootstrapService.cs:85` | `employee_identity_links` (through `IEmployeeIdentityLinkRequestService`, which only this service calls) |

D8 needs a **production-safe** first-CEO command; the existing operator tool refuses non-Development (`BootstrapEnvironmentGuard`) and is therefore not a substitute.

## 5. `employee_identity_links`: consumers outside the Identity bridge (stop-condition report)

D1 drops the table pre-launch unless a consumer other than the Identity bridge exists. Two exist, so **the table is kept** (D1 exception, recorded in [D-028](../decisions/D-028-IDENTITY-VS-ORGANIZATION.md)).

| # | Consumer | Where | What it does |
|--:|---|---|---|
| 1 | **Request-identity resolution for every module** | `Persistence/DatabaseCurrentEmployeeContextResolver.cs:22` | Resolves `(provider, tenant, subject)` → `employee_id` through `employee_identity_links`, then requires an `Active` employee. Every authenticated request in every module passes through it. Today the temporary accessor supplies provider `temporary` and subject = the employee id, so **each employee needs a link row to authenticate at all**. D5 replaces this with `sub` = `employees.id`. |
| 2 | **EmploymentPortal onboarding gate** | `Persistence/DatabaseEmploymentPortalCommandService.cs:403, 601, 1527, 1836-1837`; `DatabaseEmploymentPortalQueryService.cs:11`; `EmploymentPortalMapping.cs:12, 65` | `Activate` (and other operations that pass `requireIdentityLink: true`) fails with "requires an active identity link"; the employee detail DTO reports whether a link exists. This is employment logic, not the Identity bridge. Note: D-015 explicitly approved this as a *verify-only* use of `IEmployeeIdentityLinkQueryService`, so the owner may judge it part of the sanctioned bridge contract; either way it is a reader outside the bridge itself. |
| — | Writers (bridge side, not consumers) | `DatabaseEmployeeIdentityLinkRequestService.cs:28`; dev seeders (§4) | Only `Bootstrap.Cli identity-link` calls the request service. |

Phase 1 must re-point consumer 1 (D5) and consumer 2 (replace the link check with an Identity credential-existence contract) before the table can be dropped. Dropping it afterwards is an ordinary additive migration, so this does not block launch.

## 6. Files that hard-code role-code strings

There is no shared `RoleCodes` class today (`BuildingBlocks …Authorization.RoleCodes` does not exist). D1 requires one class and replacement of all 7 copies plus inline literals.

**The 7 duplicated constant sets** (each redefines some of `CEO`, `Administration`, `HeadOfDepartment`, `Employee`):

| # | File | Constants |
|--:|---|---|
| 1 | `src/Modules/Calendar/A.Square.InternalSystem.Calendar.Application/CalendarAuthorization.cs:8-10` | CEO, HeadOfDepartment, Administration |
| 2 | `src/Modules/EmploymentPortal/A.Square.InternalSystem.EmploymentPortal.Domain/EmploymentPortalOperationTypes.cs:37-40` | Employee, HeadOfDepartment, Administration, CEO (`ChiefExecutiveOfficer`) |
| 3 | `src/Modules/FilesRepository/A.Square.InternalSystem.FilesRepository.Application/FilesRepositoryAuthorization.cs:8` | CEO |
| 4 | `src/Modules/Organization/A.Square.InternalSystem.Organization.Application/ServiceManagement/ServiceManagementAccess.cs:7-8` | CEO, HeadOfDepartment |
| 5 | `src/Modules/TaskManagement/A.Square.InternalSystem.TaskManagement.Application/TaskManagementAuthorization.cs:7-9` | CEO, Administration, HeadOfDepartment |
| 6 | `src/Modules/VendorDirectory/A.Square.InternalSystem.VendorDirectory.Application/VendorDirectoryAuthorization.cs:13-14` | CEO, HeadOfDepartment |
| 7 | `src/Modules/Website/Cms/A.Square.InternalSystem.Website.Cms.Application/CmsContentAccess.cs:7-8` | CEO, Administration |

**Inline literals and aliases:**

| File | Line | Note |
|---|--:|---|
| `src/Modules/Employment/A.Square.InternalSystem.Employment.Application/CompanyManifest.cs` | 360, 366 | `"HeadOfDepartment"` in validation |
| `src/Modules/Profiles/A.Square.InternalSystem.Profiles.Application/ProfilePatchModels.cs` | 40 | `"CEO"` in an authorization check |
| `src/Modules/Organization/A.Square.InternalSystem.Organization.Persistence/OrganizationModelConfigurationContributor.cs` | 128-131 | seed rows (`Employee`, `HeadOfDepartment`, `Administration`, `CEO`); reference data, not logic |
| `src/Modules/Identity/A.Square.InternalSystem.Identity.Infrastructure/Persistence/Seeding/IdentityDevelopmentAdminSeeder.cs` | 138-139 | `"Administration"` as an Identity role (goes away with D1) |
| `src/Modules/MeetingDetails/A.Square.InternalSystem.MeetingDetails.Application/MeetingDetailsAuthorization.cs` | 9, 43 | aliases `CalendarAuthorization`'s constant; not an independent copy |

## 7. `*JsonStrictObjectParser` classes

Five, all `internal static class` in module `Api` projects:

| Class | File |
|---|---|
| `CalendarJsonStrictObjectParser` | `src/Modules/Calendar/A.Square.InternalSystem.Calendar.Api/CalendarJsonStrictObjectParser.cs` |
| `EmploymentPortalJsonStrictObjectParser` | `src/Modules/EmploymentPortal/A.Square.InternalSystem.EmploymentPortal.Api/EmploymentPortalJsonStrictObjectParser.cs` |
| `MeetingDetailsJsonStrictObjectParser` | `src/Modules/MeetingDetails/A.Square.InternalSystem.MeetingDetails.Api/MeetingDetailsJsonStrictObjectParser.cs` |
| `TaskManagementJsonStrictObjectParser` | `src/Modules/TaskManagement/A.Square.InternalSystem.TaskManagement.Api/TaskManagementJsonStrictObjectParser.cs` |
| `VendorDirectoryJsonStrictObjectParser` | `src/Modules/VendorDirectory/A.Square.InternalSystem.VendorDirectory.Api/VendorDirectoryJsonStrictObjectParser.cs` |

Each of those modules also has its own `*BodyJsonParser` / `*JsonParser` beside it (Calendar, MeetingDetails, TaskManagement, VendorDirectory, EmploymentPortal, FilesRepository, Profiles), so the duplication is wider than the five strict parsers.
