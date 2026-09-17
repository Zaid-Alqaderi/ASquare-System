---
title: A Square Internal System Module and Table Ownership
version: 1.5
status: shared-foundation-ratified
last_updated: 2026-09-16
---

# 1. Rule

Every physical table and migration has one write owner. A dependent module may read through an application contract or reference an owner-issued key, but must not update another module's table directly.

The 11 shared-foundation table owners are ratified and implemented. Website SoT packaging is ratified under D-026 (persistence) and D-027 (module ownership refactor).

# 2. Ownership matrix

| Owner                                    | Logical tables                                                                                                                                               | Main dependants                                                                                                                                        |
| ---------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Shared Organization                      | `departments`, `organizational_groups`, `organizational_group_memberships`                                                                                   | Every internal module                                                                                                                                  |
| Employment Portal                        | `employees`, `employee_status_history`, `employee_job_assignments`, `employee_department_memberships`, `employee_role_assignments`, `employment_change_sets` | Profiles, Calendar, Tasks, Chat, all audit attribution                                                                                                 |
| Authentication integration               | `employee_identity_links`                                                                                                                                    | Request identity resolution                                                                                                                            |
| Authorization foundation                 | `roles` and policy-query contracts                                                                                                                           | Every protected module                                                                                                                                 |
| Identity — worker/machine authentication | `identity_workers`, `identity_machine_clients`, `identity_machine_client_credentials`, `identity_machine_client_scopes`                                      | Human Identity Worker, MFA Worker and Machine Identity Worker (Layer 1 worker auth); external machine clients (Layer 2/3 client auth and scope checks) |
| Careers                                  | `career_opportunities`, `opportunity_skills`                                                                                                                 | Website.Submissions                                                                                                                                    |
| Services                                 | `services`, `service_revisions`, `service_catalogs`, `service_catalog_revisions`, `service_catalog_entries`                                                   | Website.Submissions, Website.Content publication events                                                                                                |
| Website.Content                          | `website_departments` (DepartmentPageContent), `department_*`, company/contact/home/legal CMS, `portfolio_*`, website `*_publication_events`, `content_authorization_audit_events`, `content_baseline_applications` | Public read APIs (future)                                                                                                                              |
| Website.Submissions                      | `career_applications`, `cv_files`, `service_requests`, attachments, status histories, `meeting_bookings`, `notification_outbox`                              | Workers/email (future)                                                                                                                                 |
| ContentGovernance (deferred)             | `entra_role_assignment_audit_events` only                                                                                                                    | Future Identity/authz ingest owner TBD — not website-specific                                                                                          |
| Profiles                                 | `employee_profiles`, `employee_profile_skills`                                                                                                               | Directory, participant display projections                                                                                                             |
| Calendar                                 | `calendar_entries`, `calendar_entry_participants`, `calendar_external_participants`                                                                          | Meeting Details                                                                                                                                        |
| Meeting Details                          | `meeting_details`, `meeting_discussion_points`, `meeting_decisions`, `meeting_action_items`                                                                  | Tasks through optional explicit link                                                                                                                   |
| Tasks                                    | `tasks`, `task_assignments`, `task_assignment_status_history`                                                                                                | Meeting action-item traceability                                                                                                                       |
| Vendors                                  | `vendors`, `vendor_contacts`, `vendor_service_offerings`, `vendor_links`                                                                                     | Events workflows                                                                                                                                       |
| File-storage foundation                  | `stored_file_objects`                                                                                                                                        | Profiles, Files Repository, Chat                                                                                                                       |
| Files Repository                         | `repository_files`, `repository_file_versions`, `repository_file_access_audit_events`                                                                        | All active employees                                                                                                                                   |
| Chat                                     | `chat_conversations`, `chat_conversation_members`, `chat_messages`, `chat_message_events`, `chat_attachments`                                                | File-storage foundation                                                                                                                                |
| Shared integration/audit                 | Cross-cutting audit/outbox tables explicitly assigned during physical design                                                                                 | Sensitive modules                                                                                                                                      |

# 3. Shared references

- All internal business foreign keys use local `employee_id` for actor and employee references.
- Provider subjects remain isolated in `employee_identity_links`.
- Authentication integration is the sole write owner of `employee_identity_links`. Employment Portal may initiate an onboarding or linking request through an approved application contract, but it must not write that table directly.
- Profiles do not own name, email, title, department, roles or employment status.
- Calendar does not own employee or department records.
- Careers, Services, Portfolio items, and service requests FK Organization `departments` (canonical HR IDs). Website department page CMS uses `website_departments.organization_department_id`.
- Website.Submissions does not own Careers or Services; applications/requests reference those modules.
- Calendar owns both Department and CompanyWide Project entries within `calendar_entries`; this requirement introduces no `projects` table, multi-department association, separate Project module or write owner, and no project-management status, budgets, members, files, tasks or progress tracking.
- Meeting Details does not duplicate calendar authorization or visibility fields.
- Tasks own formal tasks; Meeting Details own meeting action items.
- File-storage owns Blob-object metadata; Repository, Profiles and Chat own their respective business relationships.

# 4. Migration ownership

D-007 ratifies one `InternalSystemDbContext`, the `A.Square.InternalSystem.Persistence` migrations assembly, one model snapshot, the `internal` schema and a serialized migration sequence controlled by a designated migration maintainer. `InitialInternalFoundation` implements only the ratified shared tables. `AddWebsiteSourceOfTruth` (D-026) adds website SoT tables. `AddCanonicalDepartmentOwnership` (D-027) remaps business department FKs to Organization and inlines CMS org links.

Before a later migration, ratify its physical fields, named constraints/indexes, sole owners, sequence and contracts. Feature authors provide mappings through an owner-specific configuration-only project implementing `IInternalModelConfigurationContributor`. Those projects reference the EF-only persistence abstraction and their own Domain model, never the writable `A.Square.InternalSystem.Persistence` assembly. The central assembly explicitly composes approved contributors and remains the sole context, snapshot and migration stream.

# 5. Proposed dependency order

1. Shared Organization, Employment, Authorization and authentication-link foundation
2. Authentication provider adapter supplied through the approved handoff contract
3. Website SoT persistence (D-026) and ownership packaging (D-027) — Domain/Persistence
4. File-storage foundation if profile photographs are included immediately
5. Profiles
6. Calendar
7. Meeting Details
8. Tasks and optional action-item link
9. Remaining modules according to their dependencies

# 6. Change control

Moving a table to another owner requires an approved decision record covering data migration, API/application-contract changes, deployment order and rollback. Convenience is not sufficient justification for cross-module writes.
