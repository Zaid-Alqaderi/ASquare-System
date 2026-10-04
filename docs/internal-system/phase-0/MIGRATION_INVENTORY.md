# Phase 0 — Migration Inventory

- Status: **Evidence only.** No migration was modified, deleted or regenerated.
- Measured: 2026-09-25 at `4eeb5e6` after `git fetch origin` (`origin/main` = `7e311e8`).
- Project: `src/Infrastructure/A.Square.InternalSystem.Persistence/Migrations` (single migrations assembly, D-007).

## 1. Counts and the two reconciliations

| Set | Count |
|---|---:|
| Migrations on this branch (`dotnet ef migrations list`, Persistence project + Host startup project) | **27** |
| Migrations on `origin/main` | **1** (`20260903050237_InitialInternalFoundation`) |
| Migrations only on this branch | **26** |
| Ratified by a physical-model decision packet (D-007 … D-015) | **9** |
| Not ratified by such a packet (27 − 9) | **18** |
| … of those 18, named or covered in scope by D-026 / D-027 (no physical-model packet) | 3 (`AddWebsiteSourceOfTruth`, `AddCanonicalDepartmentOwnership`, `DropEntraRoleAssignmentAuditEvents`) |
| … of those 18, covered by **no** decision at all | **15** |

**The "9" in the prompt is the ratified count, not the number of migrations on `origin/main`.** The docs count "9" because migrations 1–9 of the *ratified* sequence are documented; `origin/main` itself holds only 1 migration. The branch-only count is therefore 26, not 18.

**The review's 14 versus 15.** `INTEGRATION_INTERNAL_SYSTEM_EVALUATION.md` is not in the repository (searched the working tree, all git history and the sibling website repo), so its list could not be checked. My count is 15 unratified-by-anything. The likely one-off is `20260924125214_AddNotificationOutboxClaimedAt`, added in `95b5b45` on 2026-09-24, which may postdate the review. That is an inference. The full list of 18 is in the table below (rows with "NONE" or "scope only").

`dotnet ef migrations list` against a fresh local database shows all 27 as **Pending**; no non-local database has any applied. `dotnet ef migrations has-pending-model-changes` reports "No changes have been made to the model since the last migration", so the model and the snapshot agree today.

## 2. Inventory

Column notes:

- **Ratified by**: the decision whose text names the migration or its physical model. "scope only" = an accepted decision covers the subject but no physical-model packet exists. NONE = no decision.
- **Timestamp hand-set?**: `Y` when the `HHMMSS` part of the ID is a round value (`…0000`) rather than an EF-generated time. Evidence: IDs `…180000`, `…190000`, `…200000`, `…120000`, `…000000`.
- **Sorts out of order?**: `Y` when the migration's `.Designer.cs` model (the snapshot EF stores with it) does not equal "previous migration's model + this migration's own tables". That is the signature of two lineages merged by ID sort instead of rebased. See §3.
- **Edited after push?**: `Y-content` = behaviour changed after the first commit; `Y-bytes` = only a byte-order-mark removal (`bd85b48`, `9975ff5`), no semantic change; `N` = one commit only. All commits listed are reachable from `origin/integration/internal-system`; the exact push moment between two commits is not derivable from git.
- **Uppercase PK_/FK_/IX_?**: count of `PK_`/`FK_`/`IX_` identifiers in the file (mixed-case names EF generates for un-named keys).
- **Row version**: type of `row_version` columns the migration creates or adds.

| # | Migration ID | On origin/main? | Owning module | Ratified by | Timestamp hand-set? | Sorts out of order? | Edited after push? | Uppercase PK_/FK_/IX_? | Row version type |
|--:|---|---|---|---|---|---|---|---|---|
| 1 | 20260903050237_InitialInternalFoundation | **Y** | Organization (11 foundation tables) | D-007 | N | N | N | N (0) | Guid ×3 |
| 2 | 20260908212048_AddSharedAuditFoundation | N | SharedAudit | D-008 / MIGRATION_STRATEGY | N | N | N | N (0) | — |
| 3 | 20260908212823_AddEmployeeProfiles | N | Profiles | D-008 | N | N | N | N (0) | Guid ×1 |
| 4 | 20260909180000_AddIdentityModule | N | Identity (18 tables) | **NONE** | **Y** | **Y** (lacks #2, #3) | N | N (0) | — |
| 5 | 20260909190000_AddIdentityWorkers | N | Identity | **NONE** | **Y** | N (continues #4) | N | N (0) | — |
| 6 | 20260909194410_AddCalendarEntries | N | Calendar | D-009 | N | **Y** (lacks #4, #5) | N | N (0) | Guid ×1 |
| 7 | 20260910165614_AddMeetingDetails | N | MeetingDetails | D-010 | N | N (continues #6) | N | N (0) | Guid ×1 |
| 8 | 20260911180000_AddMfaEnrollmentTokens | N | Identity | **NONE** | **Y** | **Y** (lacks #2, #3, #6, #7) | N | N (0) | — |
| 9 | 20260911200000_AddWorkerSecretRotation | N | Identity | **NONE** | **Y** | N (continues #8) | N | N (0) | — |
| 10 | 20260913123411_AddMachineClientScopes | N | Identity | **NONE** | N | N (continues #9) | Y-bytes (`9975ff5`) | N (0) | — |
| 11 | 20260916104546_AddWebsiteSourceOfTruth | N | Website (Content, Cms, Submissions, Careers, Services: 51 tables) | D-026 (scope only) | N | N (continues #10) | N | **Y (93)** | **long ×10** |
| 12 | 20260916132411_AddCanonicalDepartmentOwnership | N | Website / Organization boundary | D-027 (scope only) | N | N (continues #11) | N | **Y (24)** | — |
| 13 | 20260917155434_AddHomeContactPublicationEvents | N | Website.Cms | **NONE** | N | N (continues #11) | N | **Y (2)** | — |
| 14 | 20260917173745_AddMeetingBookingStatusHistory | N | Website.Submissions | **NONE** | N | N (continues #11) | Y-bytes (`bd85b48`) | **Y (2)** | — |
| 15 | 20260918111649_AddMeetingTypesAndServiceRequestLink | N | Website.Submissions | **NONE** | N | N (continues #11) | Y-bytes (`bd85b48`) | **Y (5)** | — |
| 16 | 20260918202831_AddVendorDirectory | N | VendorDirectory | D-012 | N | **Y** (lacks #4, #5, #8–#15) | N | N (0) | Guid ×1 |
| 17 | 20260919103856_AddChatAndFileStorageFoundation | N | Chat + FileStorage (`stored_file_objects`) | **NONE** (only `docs/chat/decisions.md`) | N | **Y** (lacks #2, #3, #6, #7, #16) | Y-bytes (`bd85b48`) | N (0) | long ×2 |
| 18 | 20260919114927_AddChatAttachmentConcurrencyToken | N | Chat | **NONE** | N | N (continues #17) | Y-bytes (`bd85b48`) | N (0) | long ×1 (adds column) |
| 19 | 20260919115130_AddChatEventReplayPosition | N | Chat | **NONE** | N | N (continues #17) | Y-bytes (`bd85b48`) | N (0) | — |
| 20 | 20260919120000_ExpandNotificationOutboxAggregateTypes | N | Website.Submissions (outbox; widened for Chat) | **NONE** | **Y** | N (continues #17) | N | N (0) | — |
| 21 | 20260920005925_AddTaskManagement | N | TaskManagement | D-013 | N | **Y** (lacks #4, #5, #8–#15, #17–#20) | N | N (0) | Guid ×2 |
| 22 | 20260920131432_AddChatMemberArchive | N | Chat | **NONE** | N | **Y** (lacks #2, #3, #6, #7, #16, #21) | Y-bytes (`bd85b48`) | N (0) | — |
| 23 | 20260920134945_AddChatAttachmentStorageRemoved | N | Chat | **NONE** | N | N (continues #22) | Y-bytes (`bd85b48`) | N (0) | — |
| 24 | 20260920151313_AddFilesRepository | N | FilesRepository (also drops and rebuilds `stored_file_objects`) | D-014 | N | **Y** (lacks Chat, Website, Identity tables) | **Y-content** (`95b5b45`: +62 lines, drops and recreates `stored_file_objects`) | N (0) | Guid ×1 |
| 25 | 20260921153136_ExpandEmploymentPortalOperations | N | EmploymentPortal / Organization (`ck_employment_change_sets_operation_type`) | D-015 | N | N (continues #24) | N | N (0) | — |
| 26 | 20260924000000_DropEntraRoleAssignmentAuditEvents | N | Website.Cms (content governance) | D-027 (scope only) | **Y** | **Y** (designer jumps to the complete model, plus a phantom `StoredFileObjectEntity`) | N | Y (1) | — |
| 27 | 20260924125214_AddNotificationOutboxClaimedAt | N | Website.Submissions (outbox) | **NONE** | N | N (designer omits the phantom `StoredFileObjectEntity`; otherwise complete) | N | N (0) | — |

### The 18 migrations with no physical-model ratification (27 − 9)

`AddIdentityModule` (#4), `AddIdentityWorkers` (#5), `AddMfaEnrollmentTokens` (#8), `AddWorkerSecretRotation` (#9), `AddMachineClientScopes` (#10), `AddWebsiteSourceOfTruth` (#11, D-026 scope only), `AddCanonicalDepartmentOwnership` (#12, D-027 scope only), `AddHomeContactPublicationEvents` (#13), `AddMeetingBookingStatusHistory` (#14), `AddMeetingTypesAndServiceRequestLink` (#15), `AddChatAndFileStorageFoundation` (#17), `AddChatAttachmentConcurrencyToken` (#18), `AddChatEventReplayPosition` (#19), `ExpandNotificationOutboxAggregateTypes` (#20), `AddChatMemberArchive` (#22), `AddChatAttachmentStorageRemoved` (#23), `DropEntraRoleAssignmentAuditEvents` (#26, D-027 scope only), `AddNotificationOutboxClaimedAt` (#27).

The nine that are ratified: #1 (D-007), #2 and #3 (D-008), #6 (D-009), #7 (D-010), #16 (D-012), #21 (D-013), #24 (D-014), #25 (D-015).

## 3. What "sorts out of order" means here

The migrations were written on parallel lineages and merged by sorting on the ID. The IDs sort as if they were one line, but each `.Designer.cs` embeds the model of the lineage it was generated on. A migration is marked **Y** when its designer is not "previous migration's designer + its own tables". That happens at nine points: **#4, #6, #8, #16, #17, #21, #22, #24, #26**. Between those points a run of migrations continues the same lineage and is marked N.

- Identity lineage: #1 → #4 → #5 → #8 → #9 → #10 → #11 … #15 (no SharedAudit, Profiles, Calendar or MeetingDetails tables; Website tables are stacked on it from #11).
- Calendar lineage: #1 → #2 → #3 → #6 → #7 (no Identity tables).
- #16 (Vendor) jumps back to the Calendar lineage and lacks all Identity and Website tables; #17 (Chat) jumps to the Identity+Website lineage and lacks Vendor and Calendar; #21 (Tasks) and #24 (Files) jump back to the Calendar lineage again; #22 (ChatMemberArchive) jumps to the Chat lineage; #26 is the first designer that holds every table.

Consequences: the *Up/Down* operations still apply in ID order and the final snapshot (108 tables) is complete, so a linear apply works today (all 27 migrate cleanly in the test suite). But a future `dotnet ef migrations add` diffs against the last snapshot only, and any migration removal or reordering would compute a wrong diff. This is the concrete reason D3 regenerates rather than patches.

Two smaller anomalies:

- **First-commit order versus ID order** (author dates). #6 (`41b036f`, 09-10 07:07) was committed before #4/#5 (`90c96f1`, 09-10 16:07) but sorts after them; #8/#9 (`202e766`, 09-11) were committed before #7 (`0b2dd1a`, 09-13) but sort after it; #21 (`666f0d2`, 09-20 07:06) was committed before #17–#20 (`d9305dd`, 09-20 15:29) but sorts after them.
- **Phantom table.** #26's designer models a table named `StoredFileObjectEntity` that no migration creates and that the snapshot does not contain (D-016 open item B-02/O-07). #27's designer omits it again.

## 4. Byte-identity of `origin/main` migrations against this branch

| File on `origin/main` | Result |
|---|---|
| `20260903050237_InitialInternalFoundation.cs` | **byte-identical** (blob `git rev-parse` equal on both) |
| `20260903050237_InitialInternalFoundation.Designer.cs` | **byte-identical** |
| `InternalSystemDbContextModelSnapshot.cs` | **differs** (blob `8a59a03…` on main, `e346fbd…` here) |

The stop condition is "a migration on `origin/main` differs on this branch". Both migration files are identical, so I did **not** treat this as a stop. The snapshot is not a migration: EF rewrites it on every `migrations add`, so it must differ once any later migration exists (here it grows from 11 to 108 tables). It is flagged because D3 says pushed history is byte-identical "forever" and the snapshot is the one file on main that this branch necessarily changes. If the owner reads the stop condition to include the snapshot, then regeneration in D3 cannot satisfy it either, since the regenerated snapshot will also differ from main's.

## 5. Naming and row-version state (the facts behind D3)

- Snapshot: 108 tables, 108 primary keys, 171 foreign keys, 218 indexes.
- **54 of 108 PKs and 37 of 171 FKs carry no explicit name**, so EF emits its mixed-case defaults (`PK_<table>`, `FK_<dependent>_<principal>_<column>`). 0 explicitly named constraints are uppercase-prefixed. The DbContext's `ApplySnakeCaseIdentifiers` renames only columns and `IX_` indexes, not PKs or FKs.
- Row versions: 23 tables have a `RowVersion`. **10 are `Guid`**: `calendar_entries`, `departments`, `employee_profiles`, `employees`, `meeting_details`, `organizational_groups`, `repository_files`, `task_assignments`, `tasks`, `vendors`. **13 are `long`**: `chat_attachments`, `chat_conversations`, `chat_messages`, `company_profile`, `contact_catalogs`, `contact_channels`, `contact_page_content`, `department_catalogs`, `home_page_content`, `legal_documents`, `service_catalogs`, `services`, `website_departments`.
- `stored_file_objects.scan_status` allows `Infected`; `cv_files` and `service_request_attachments` allow `Malicious` (`ck_*_scan_status`).

## 6. Schema changes required before the first production migration

Rule (launch facts): anything that fixes history, naming, row versions or duplicated models must land **before** the first production migration; additive restructures afterwards are ordinary migrations.

Because `InitialInternalFoundation` stays byte-identical (D3), every change below to an Organization-owned table is expressed as a delta on top of it in the regenerated "Organization" step, not as an edit to migration #1.

| # | Change | Source module(s) | Required by |
|--:|---|---|---|
| S1 | Drop `identity_employees`, `identity_roles`, `identity_employee_roles`, `identity_permissions`, `identity_role_permissions` (5 tables). | Identity | D-028 (D1) |
| S2 | Re-point every Identity table that has an `employee_id` (or `assigned_by`) FK to `employees.id` with a real FK: `identity_employee_activations`, `identity_employee_credentials`, `identity_employee_sessions`, `identity_mfa_*`, `identity_recovery_codes`, `identity_password_reset_tokens`. JWT `sub` = `employees.id`. | Identity → Organization | D-028 (D1), D-035 (D5) |
| S3 | Move the fields that live only on `identity_employees` and are still needed into Identity **credential-level security state**: `authentication_version`, `failed_login_count`, `lockout_level`, `lockout_until`, `last_login_at`, `mfa_enabled`. `Suspended` / `Locked` become credential state, not employee status; `Pending` → `PendingOnboarding`; `Disabled` / `Offboarded` → `Deactivated`. `identity_employees.department_id` and its status enum disappear. | Identity | D-028 (D1) |
| S4 | **`employee_identity_links` is kept, not dropped.** D1 drops it unless Task 4 finds a consumer other than the Identity bridge; two exist (see WRITE_OWNERSHIP_MATRIX.md §5). | Organization | D-028 (D1 exception) |
| S5 | Delete the Azure/duplicate `stored_file_objects` mapping and the phantom `StoredFileObjectEntity`; keep one mapping, one writer. | FileStorage, Chat | D-034 (D4), D-016 open item |
| S6 | Unify scan status on `Malicious`: change `ck_stored_file_objects_scan_status` from `Infected` to `Malicious`, and migrate any stored `Infected` values (none can exist in production: nothing is applied). | FileStorage | D-034 (D4) |
| S7 | Convert row versions `long` → `Guid` on 13 tables: 10 Website/Services (`company_profile`, `contact_catalogs`, `contact_channels`, `contact_page_content`, `department_catalogs`, `home_page_content`, `legal_documents`, `service_catalogs`, `services`, `website_departments`) and 3 Chat (`chat_attachments`, `chat_conversations`, `chat_messages`). Entity types and mappings change with it. | Website.*, Services, Chat | D-033 (D3) |
| S8 | snake_case every table, column, PK, FK and index name: name the 54 un-named PKs and 37 un-named FKs, and extend the central convention so future ones cannot regress. Add an architecture test. | all modules; concentrated in Website.* (migrations #11–#15) | D-033 (D3) |
| S9 | Regenerate the 26 branch-only migrations as one migration per module in dependency order (Organization → Identity → FileStorage → Services → Website.Content incl. Cms → Submissions incl. outbox → Careers → Chat); EF timestamps only, no hand-set timestamps. Delete the 26 branch-only files and rebuild the snapshot. `InitialInternalFoundation` is untouched. | all | D-033 (D3) |
| S10 | Move the Cms tables (`*_publication_events`, `content_authorization_audit_events`, `content_baseline_applications`) into the Website.Content regeneration step (D3 lists "Website.Content (including Cms's tables)"). Ownership at launch stays with Website.Cms. | Website.Cms | D-033 (D3), D-031 |
| S11 | Add the internal Submissions review schema pieces the review API needs, if any beyond the existing `*_status_history` tables (note + actor per transition). The existing history tables already carry `reason`, reviewer subject and correlation id. | Website.Submissions | D-036 (D6) |
| S12 | Apply the `Infected`→`Malicious` and `Guid` row-version changes inside the regenerated Chat / FileStorage / Website steps, not as follow-up migrations. | FileStorage, Chat, Website | D-033, D-034 |

Gap to resolve during Phase 1 (risk R1, not a new decision): D3's dependency list names eight modules, but the branch-only migrations also include SharedAudit (#2), Profiles (#3), Calendar (#6), MeetingDetails (#7), VendorDirectory (#16), TaskManagement (#21), FilesRepository (#24) and the EmploymentPortal check-constraint expansion (#25). D3 says every branch-only migration is regenerated but gives no position for those seven in the order. SharedAudit must precede any module that writes audit rows.
