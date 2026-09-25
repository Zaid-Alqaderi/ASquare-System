# D-031 — Website.Cms Module (Retroactive Ratification)

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Website.Cms
- Related: [D-026](D-026-WEBSITE-SOT-IN-INTERNAL-DATABASE.md), [D-027](D-027-WEBSITE-MODULE-OWNERSHIP-REFACTOR.md), [D-033](D-033-MIGRATION-HISTORY-REGENERATION.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md), [D-036](D-036-PUBLIC-SITE-UI-AND-SUBMISSIONS-REVIEW.md), [D-037](D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md)
- Decision label in the Phase 0 brief: **D2 (Website.Cms)**

## Context

D-026 and D-027 accepted the website source of truth and the module packaging but never ratified a physical model for the content tables or for the Cms module that edits them. Website.Cms writes the tables that Website.Content maps and reads. Its migrations are `20260916104546_AddWebsiteSourceOfTruth` (shared with four other modules), `20260917155434_AddHomeContactPublicationEvents` and `20260924000000_DropEntraRoleAssignmentAuditEvents` (D-027 already names the last one).

## Decision

Website.Cms is ratified as the **sole writer of the content tables for launch**, serving the public site's CMS inspector (drafts and publish) through `/api/v1/cms/*`. It owns:

- its **publication-event tables** (`*_publication_events`), and
- the **authorization audit table** (`content_authorization_audit_events`) and `content_baseline_applications`.

Website.Content **only reads** at launch. **Merging Cms into Content happens after launch** (D-034 target ownership). Authorization for the endpoints stays `[Authorize]` plus `CmsContentAuthorizationFilter`: CEO and Administration role holders.

Of the 26 Content-mapped tables, Cms writes these 14 at launch (drafts as `*_revisions` rows; publish updates the root row): `company_profile`, `company_profile_revisions`, `company_value_revisions`, `contact_channels`, `contact_channel_revisions`, `contact_page_content`, `contact_page_content_revisions`, `contact_page_section_revisions`, `department_feature_revisions`, `website_departments`, `department_revisions`, `home_content_block_revisions`, `home_page_content`, `home_page_content_revisions`. The other 12 (`contact_catalogs`, `contact_catalog_entries`, `contact_catalog_revisions`, `department_catalogs`, `department_catalog_entries`, `department_catalog_revisions`, `legal_documents`, `legal_document_paragraph_revisions`, `legal_document_revisions`, `legal_document_section_revisions`, `portfolio_items`, `portfolio_media`) have **no production writer today**: their rows come from migration seed data, and editing them through Cms is post-launch. The physical model of all 26 belongs to Website.Content in the same migration; only Cms's own tables are listed below.

Migrations covered (branch-only): `20260916104546_AddWebsiteSourceOfTruth` (Cms's and Content's tables), `20260917155434_AddHomeContactPublicationEvents`, `20260924000000_DropEntraRoleAssignmentAuditEvents`. The files are deleted and regenerated into the single **Website.Content** migration (which includes Cms's tables) per D-033.

Row versions on the roots convert from `long` to `Guid` (D-033): `company_profile`, `contact_catalogs`, `contact_channels`, `contact_page_content`, `department_catalogs`, `home_page_content`, `legal_documents`, `website_departments`.

### Physical model (9 tables owned by Cms; from the model snapshot at `4eeb5e6`)

#### `company_profile_publication_events`
- Columns: `id` uuid, `actor_kind` varchar(32), `actor_object_id` uuid?, `baseline_id` varchar(64)?, `baseline_payload_sha256` varchar(64)?, `company_profile_id` uuid, `company_profile_revision_id` uuid, `correlation_id` uuid, `entra_tenant_id` uuid?, `published_at` timestamptz, `system_actor_code` varchar(64)?
- Indexes: `ux_company_profile_publication_events_baseline` (CompanyProfileId,BaselineId) UNIQUE WHERE actor_kind = 'SystemBaseline'
- Checks: `ck_company_profile_publication_events_actor`, `ck_company_profile_publication_events_actor_kind`, `ck_company_profile_publication_events_sha256`
- FKs: `fk_company_profile_publication_events_revision` (?) → `company_profile_revisions` ON DELETE Restrict
#### `contact_catalog_publication_events`
- Columns: `id` uuid, `actor_kind` varchar(32), `actor_object_id` uuid?, `baseline_id` varchar(64)?, `baseline_payload_sha256` varchar(64)?, `contact_catalog_id` uuid, `contact_catalog_revision_id` uuid, `correlation_id` uuid, `entra_tenant_id` uuid?, `published_at` timestamptz, `system_actor_code` varchar(64)?
- Indexes: `ux_contact_catalog_publication_events_baseline` (ContactCatalogId,BaselineId) UNIQUE WHERE actor_kind = 'SystemBaseline'
- Checks: `ck_contact_catalog_publication_events_actor`, `ck_contact_catalog_publication_events_actor_kind`, `ck_contact_catalog_publication_events_sha256`
- FKs: `fk_contact_catalog_publication_events_revision` (?) → `contact_catalog_revisions` ON DELETE Restrict
#### `contact_channel_publication_events`
- Columns: `id` uuid, `actor_kind` varchar(32), `actor_object_id` uuid?, `baseline_id` varchar(64)?, `baseline_payload_sha256` varchar(64)?, `contact_channel_id` uuid, `contact_channel_revision_id` uuid, `correlation_id` uuid, `entra_tenant_id` uuid?, `published_at` timestamptz, `system_actor_code` varchar(64)?
- Indexes: `ux_contact_channel_publication_events_baseline` (ContactChannelId,BaselineId) UNIQUE WHERE actor_kind = 'SystemBaseline'
- Checks: `ck_contact_channel_publication_events_actor`, `ck_contact_channel_publication_events_actor_kind`, `ck_contact_channel_publication_events_sha256`
- FKs: `fk_contact_channel_publication_events_revision` (?) → `contact_channel_revisions` ON DELETE Restrict
#### `contact_page_publication_events`
- Columns: `id` uuid, `actor_kind` varchar(32), `actor_object_id` uuid?, `baseline_id` varchar(64)?, `baseline_payload_sha256` varchar(64)?, `contact_page_content_id` uuid, `contact_page_content_revision_id` uuid, `correlation_id` uuid, `entra_tenant_id` uuid?, `published_at` timestamptz, `system_actor_code` varchar(64)?
- Indexes: `ux_contact_page_publication_events_baseline` (ContactPageContentId,BaselineId) UNIQUE WHERE actor_kind = 'SystemBaseline'
- Checks: `ck_contact_page_publication_events_actor`, `ck_contact_page_publication_events_actor_kind`, `ck_contact_page_publication_events_sha256`
- FKs: `fk_contact_page_publication_events_revision` (?) → `contact_page_content_revisions` ON DELETE Restrict
#### `content_authorization_audit_events`
- Columns: `id` uuid, `action` varchar(80), `actor_object_id` uuid, `actor_tenant_id` uuid, `correlation_id` uuid?, `detail_checksum` varchar(128)?, `occurred_at` timestamptz, `result` varchar(40), `revision_id` uuid?, `subject_id` uuid, `subject_kind` varchar(80)
- Checks: `ck_content_authorization_audit_events_result`
#### `content_baseline_applications`
- Columns: `id` uuid, `applied_at` timestamptz, `baseline_id` varchar(64), `content_checksum` varchar(64), `migration_correlation_id` uuid, `system_actor_code` varchar(64)
- Indexes: `ux_content_baseline_applications_baseline_id` (BaselineId) UNIQUE
- Checks: `ck_content_baseline_applications_content_checksum`, `ck_content_baseline_applications_system_actor_code`
#### `department_catalog_publication_events`
- Columns: `id` uuid, `actor_kind` varchar(32), `actor_object_id` uuid?, `baseline_id` varchar(64)?, `baseline_payload_sha256` varchar(64)?, `correlation_id` uuid, `department_catalog_id` uuid, `department_catalog_revision_id` uuid, `entra_tenant_id` uuid?, `published_at` timestamptz, `system_actor_code` varchar(64)?
- Indexes: `ux_department_catalog_publication_events_baseline` (DepartmentCatalogId,BaselineId) UNIQUE WHERE actor_kind = 'SystemBaseline'
- Checks: `ck_department_catalog_publication_events_actor`, `ck_department_catalog_publication_events_actor_kind`, `ck_department_catalog_publication_events_sha256`
- FKs: `fk_department_catalog_publication_events_revision` (?) → `department_catalog_revisions` ON DELETE Restrict
#### `department_publication_events`
- Columns: `id` uuid, `actor_kind` varchar(32), `actor_object_id` uuid?, `baseline_id` varchar(64)?, `baseline_payload_sha256` varchar(64)?, `correlation_id` uuid, `department_id` uuid, `department_revision_id` uuid, `entra_tenant_id` uuid?, `published_at` timestamptz, `system_actor_code` varchar(64)?
- Indexes: `ux_department_publication_events_baseline` (DepartmentId,BaselineId) UNIQUE WHERE actor_kind = 'SystemBaseline'
- Checks: `ck_department_publication_events_actor`, `ck_department_publication_events_actor_kind`, `ck_department_publication_events_sha256`
- FKs: `fk_department_publication_events_revision` (?) → `department_revisions` ON DELETE Restrict
#### `home_page_publication_events`
- Columns: `id` uuid, `actor_kind` varchar(32), `actor_object_id` uuid?, `baseline_id` varchar(64)?, `baseline_payload_sha256` varchar(64)?, `correlation_id` uuid, `entra_tenant_id` uuid?, `home_page_content_id` uuid, `home_page_content_revision_id` uuid, `published_at` timestamptz, `system_actor_code` varchar(64)?
- Indexes: `ux_home_page_publication_events_baseline` (HomePageContentId,BaselineId) UNIQUE WHERE actor_kind = 'SystemBaseline'
- Checks: `ck_home_page_publication_events_actor`, `ck_home_page_publication_events_actor_kind`, `ck_home_page_publication_events_sha256`
- FKs: `fk_home_page_publication_events_revision` (?) → `home_page_content_revisions` ON DELETE Restrict

## Consequences

- Two audit mechanisms exist: Cms's `content_authorization_audit_events` (authorization decisions) and `shared_audit_events` (D-034). New who-did-what events go through `ISharedAuditEventWriter`; domain history tables stay.
- The public site calls Cms cross-origin with credentials; CORS for `/api/v1/cms/*` admits the public-site origin (D-037).
- `entra_role_assignment_audit_events` stays dropped (D-027).
- An internal Cms UI comes after launch.

## Implementing phase

**Pre-launch** for row-version and naming changes (regeneration) and the CORS/CSRF pieces; the Cms→Content merge and the internal Cms UI are **post-launch**.

## Docs amended

`docs/internal-system/MODULE_OWNERSHIP.md`, `docs/internal-system/README.md`.
