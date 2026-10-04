# D-032 — Website.Submissions Module (Retroactive Ratification)

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Website.Submissions
- Related: [D-026](D-026-WEBSITE-SOT-IN-INTERNAL-DATABASE.md), [D-027](D-027-WEBSITE-MODULE-OWNERSHIP-REFACTOR.md), [D-033](D-033-MIGRATION-HISTORY-REGENERATION.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md), [D-036](D-036-PUBLIC-SITE-UI-AND-SUBMISSIONS-REVIEW.md), [D-049](D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md)
- Decision label in the Phase 0 brief: **D2 (Website.Submissions)**

## Context

Website.Submissions implements public intake and the notification outbox. Its tables came from `20260916104546_AddWebsiteSourceOfTruth`, `20260917173745_AddMeetingBookingStatusHistory`, `20260918111649_AddMeetingTypesAndServiceRequestLink`, `20260919120000_ExpandNotificationOutboxAggregateTypes` and `20260924125214_AddNotificationOutboxClaimedAt`, none ratified. It also contains code that does not belong to it: `ServiceManagementCommandHandler` (the single `services*` writer until a Services module exists) and `UnconfiguredMalwareScanner`.

## Decision

For launch, Website.Submissions is ratified with this scope:

- **Career applications**, **service requests**, **meeting bookings**, **meeting types** and the **status history** tables of each.
- **Both background workers**: the attachment-scan worker and the notification-outbox worker.
- **The notification outbox** (`notification_outbox`), with Chat enqueueing into it (D-034).
- The **internal review API is added before launch** (D-036): Administration Committee members can list and view; the CEO can transition all submission types. D-049 additionally gives active global Administration list, view, and transition authority for career applications and service requests; meeting-booking transitions remain CEO-only.

Intake stays as built: anonymous `POST` endpoints with the `X-ASQ-Turnstile-Token` header, idempotency keys, privacy-consent capture, and an outbox e-mail receipt.

Migrations covered (branch-only): the five above. The files are deleted and regenerated into the **Submissions** migration (outbox included) per D-033.

`cv_files` and `service_request_attachments` stay in Submissions at launch; moving that file metadata to `stored_file_objects` is post-launch (D-034). Before launch Submissions adopts the single `IFileScanner` and the single scan-status enum with `Malicious` (`Infected` is removed); `UnconfiguredMalwareScanner` is deleted.

### Physical model (10 tables owned by Submissions; from the model snapshot at `4eeb5e6`)

#### `career_application_status_history`
- Columns: `id` uuid, `career_application_id` uuid, `changed_at` timestamptz, `correlation_id` varchar(100)?, `new_business_status` varchar(30), `previous_business_status` varchar(30)?, `reason` text?, `reviewer_display_snapshot` varchar(200)?, `reviewer_subject` varchar(200)
- Indexes: `ix_career_application_status_history_career_application_id` (CareerApplicationId)
- Checks: `ck_career_application_status_history_new_business_status`, `ck_career_application_status_history_previous_business_status`
- FKs: (EF default name) (CareerApplicationId) → `career_applications` ON DELETE Restrict
#### `career_applications`
- Columns: `id` uuid, `applicant_name` varchar(100), `business_status` varchar(30)?, `cover_note` text?, `created_at` timestamptz, `email` varchar(254), `idempotency_key` uuid, `opportunity_id` uuid, `phone` varchar(32)?, `privacy_consent_at` timestamptz, `privacy_policy_version` varchar(50), `reference_code` varchar(32), `request_fingerprint` character(64), `security_status` varchar(30), `workflow_version` bigint
- Indexes: `ix_career_applications_idempotency_key` (IdempotencyKey) UNIQUE; `ix_career_applications_opportunity_id` (OpportunityId); `ix_career_applications_reference_code` (ReferenceCode) UNIQUE; `ix_career_applications_business_status_created_at` (BusinessStatus,CreatedAt)
- Checks: `ck_career_applications_business_status`, `ck_career_applications_reference_code`, `ck_career_applications_security_business_coupling`, `ck_career_applications_security_status`
- FKs: (EF default name) (OpportunityId) → `career_opportunities` ON DELETE Restrict
#### `cv_files`
- Columns: `id` uuid, `application_id` uuid, `checksum` character(64), `content_type` varchar(100), `original_filename` varchar(255), `scan_status` varchar(30), `scanned_at` timestamptz?, `size_bytes` bigint, `storage_key` varchar(512), `uploaded_at` timestamptz
- Indexes: `ix_cv_files_application_id` (ApplicationId) UNIQUE; `ix_cv_files_storage_key` (StorageKey) UNIQUE
- Checks: `ck_cv_files_scan_status`, `ck_cv_files_size_bytes`
- FKs: (EF default name) (ApplicationId) → `career_applications` ON DELETE Restrict
#### `meeting_booking_status_history`
- Columns: `id` uuid, `changed_at` timestamptz, `correlation_id` varchar(100)?, `meeting_booking_id` uuid, `new_business_status` varchar(30), `previous_business_status` varchar(30)?, `reason` text?, `reviewer_display_snapshot` varchar(200)?, `reviewer_subject` varchar(200)
- Indexes: `ix_meeting_booking_status_history_meeting_booking_id` (MeetingBookingId)
- Checks: `ck_meeting_booking_status_history_new_business_status`, `ck_meeting_booking_status_history_previous_business_status`
- FKs: (EF default name) (MeetingBookingId) → `meeting_bookings` ON DELETE Restrict
#### `meeting_bookings`
- Columns: `id` uuid, `business_status` varchar(30)?, `created_at` timestamptz, `duration_minutes` integer, `email` varchar(254), `idempotency_key` uuid, `meeting_type_id` uuid, `notes` text?, `privacy_consent_at` timestamptz, `privacy_policy_version` varchar(50), `reference_code` varchar(32), `request_fingerprint` character(64), `requester_name` varchar(160), `scheduled_date` date, `security_status` varchar(30), `service_request_id` uuid?, `start_time` time without time zone, `topic` varchar(500)
- Indexes: `ix_meeting_bookings_idempotency_key` (IdempotencyKey) UNIQUE; `ix_meeting_bookings_meeting_type_id` (MeetingTypeId); `ix_meeting_bookings_reference_code` (ReferenceCode) UNIQUE; `ux_meeting_bookings_service_request_id` (ServiceRequestId) UNIQUE WHERE service_request_id IS NOT NULL; `ix_meeting_bookings_business_status_created_at` (BusinessStatus,CreatedAt)
- Checks: `ck_meeting_bookings_business_status`, `ck_meeting_bookings_duration_minutes`, `ck_meeting_bookings_reference_code`, `ck_meeting_bookings_security_business_coupling`, `ck_meeting_bookings_security_status`
- FKs: (EF default name) (MeetingTypeId) → `meeting_types` ON DELETE Restrict; (EF default name) (ServiceRequestId) → `service_requests` ON DELETE Restrict
#### `meeting_types`
- Columns: `id` uuid, `code` varchar(40), `created_at` timestamptz, `is_active` boolean, `name` varchar(100)
- Indexes: `ux_meeting_types_code` (Code) UNIQUE
#### `notification_outbox`
- Columns: `id` uuid, `aggregate_id` uuid, `aggregate_type` varchar(30), `attempt_count` integer, `claimed_at` timestamptz?, `created_at` timestamptz, `last_error` text?, `next_attempt_at` timestamptz, `notification_type` varchar(60), `payload_json` jsonb, `recipient` varchar(254), `sent_at` timestamptz?, `status` varchar(30)
- Indexes: `ix_notification_outbox_status_next_attempt_at` (Status,NextAttemptAt)
- Checks: `ck_notification_outbox_aggregate_type`, `ck_notification_outbox_attempt_count_nonnegative`, `ck_notification_outbox_status`
#### `service_request_attachments`
- Columns: `id` uuid, `checksum` character(64), `content_type` varchar(100), `original_filename` varchar(255), `scan_status` varchar(30), `scanned_at` timestamptz?, `service_request_id` uuid, `size_bytes` bigint, `storage_key` varchar(512), `uploaded_at` timestamptz
- Indexes: `ix_service_request_attachments_service_request_id` (ServiceRequestId); `ix_service_request_attachments_storage_key` (StorageKey) UNIQUE
- Checks: `ck_service_request_attachments_scan_status`, `ck_service_request_attachments_size_bytes`
- FKs: (EF default name) (ServiceRequestId) → `service_requests` ON DELETE Restrict
#### `service_request_status_history`
- Columns: `id` uuid, `changed_at` timestamptz, `correlation_id` varchar(100)?, `new_business_status` varchar(30), `previous_business_status` varchar(30)?, `reason` text?, `reviewer_display_snapshot` varchar(200)?, `reviewer_subject` varchar(200), `service_request_id` uuid
- Indexes: `ix_service_request_status_history_service_request_id` (ServiceRequestId)
- Checks: `ck_service_request_status_history_new_business_status`, `ck_service_request_status_history_previous_business_status`
- FKs: (EF default name) (ServiceRequestId) → `service_requests` ON DELETE Restrict
#### `service_requests`
- Columns: `id` uuid, `budget_range` varchar(100)?, `business_status` varchar(30)?, `created_at` timestamptz, `department_id` uuid, `detailed_description` text, `email` varchar(254), `idempotency_key` uuid, `organization` varchar(150)?, `phone` varchar(32)?, `preferred_timeline` varchar(200)?, `privacy_consent_at` timestamptz, `privacy_policy_version` varchar(50), `reference_code` varchar(32), `request_fingerprint` character(64), `request_title` varchar(160), `requester_name` varchar(100), `security_status` varchar(30), `service_id` uuid?, `workflow_version` bigint
- Indexes: `ix_service_requests_department_id` (DepartmentId); `ix_service_requests_idempotency_key` (IdempotencyKey) UNIQUE; `ix_service_requests_reference_code` (ReferenceCode) UNIQUE; `ix_service_requests_business_status_created_at` (BusinessStatus,CreatedAt); `ix_service_requests_service_id_department_id` (ServiceId,DepartmentId)
- Checks: `ck_service_requests_business_status`, `ck_service_requests_reference_code`, `ck_service_requests_security_business_coupling`, `ck_service_requests_security_status`
- FKs: (EF default name) (DepartmentId) → `departments` ON DELETE Restrict; (EF default name) (?) → `services` ON DELETE Restrict

## Consequences

- Until the file pipeline lands, every CV and attachment ends in a non-clean state, because `UnconfiguredMalwareScanner` returns `Failed` and Production refuses the local file store (`FileStorageInfrastructureExtensions`). This is a launch blocker that D-034 resolves.
- `ServiceManagementCommandHandler` stays here only until the Services module split (post-launch, D-034).
- The review API introduces the first Submissions writes that are not public intake; each transition writes the status-history row, a shared audit event and an outbox e-mail (D-036).
- Row versions: Submissions tables carry none.

## Implementing phase

**Pre-launch** for the review API, the shared file pipeline and regeneration. Moving file metadata to `stored_file_objects` and moving the outbox to BuildingBlocks are **post-launch**.

## Docs amended

`docs/internal-system/MODULE_OWNERSHIP.md`, `docs/internal-system/PUBLIC_SITE_RECONCILIATION.md`, `docs/internal-system/README.md`.
