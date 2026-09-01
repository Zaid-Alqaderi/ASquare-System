---
title: "D-18 — Internal workflow, roles, permissions, and audit"
status: "Implemented contract — Website-owned workflow and Internal proxy complete; identity/provider/portal production gates remain"
id: D-18
date: 2026-08-17
checkpoint: 12A
---

# D-18: Internal workflow, roles, permissions, and audit

## Status

Locked architecture for Checkpoint 12A. The Website-owned submission management API, additive audit/concurrency migrations, and Internal proxy are implemented. Launch application roles, Department-scope mapping, the allowed transition matrix, reason-code allowlists, minimum inbox capabilities, actor-audit fields, and `workflow_version` concurrency remain the governing contract. The Internal portal surface and live identity/provider evidence remain deployment gates.

INT-19 narrows mutation authority for this Internal product to CEO actors.
Website and Internal boundaries both enforce CEO-only transitions; the historical
D-18 reviewer/decision-manager tuples remain role vocabulary and future direct
portal provenance, not additional authority through the current proxy.

Assignment, reopen, administrative correction, portal deletion, bulk actions, and several search/export features are **deferred features requiring a future owner decision**. They are not launch features.

Historical **D-13** remains authoritative for the separate Host/deployment/auth boundary. The Checkpoint 10A role sketch (`CareersReviewer`, `DepartmentReviewer`, `Administrator`) is **superseded for launch application roles** by this record. There is no super-admin application role.

## Context

D-13 requires a minimum authenticated inbox before public enablement, including status changes, reviewer identity, and audit. Checkpoint 10A left per-transition permissions, reasons, reopen, terminal behaviour, assignment, correction, and deletion as owner gates ([`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §15.4). This record locks the launch matrix.

Foundation tables `career_application_status_history` and `service_request_status_history` already exist via `AddSubmissionFoundation`, including `reviewer_subject` and `reviewer_display_snapshot`. The additive `AddSubmissionWorkflowManagement`, `AddSubmissionWorkflowActorDisplayName`, and `AddSubmissionWorkflowAuditChecks` migrations add the launch audit/concurrency fields without rewriting the foundation migration. Website handlers and protected endpoints plus Internal proxy routes are implemented; the portal UI and live identity/provider gates remain outside this package-complete slice.

## Decision

### 1. Application roles (locked)

The six names below are **capability roles**. Department scope is not implied by the role name.

| Role | Purpose |
| ---- | ------- |
| `CareerReviewer` | Scoped Career Application review |
| `CareerDecisionManager` | Career reviewer permissions plus final Career decisions |
| `ServiceRequestReviewer` | Scoped Service Request review |
| `ServiceRequestDecisionManager` | Service reviewer permissions plus Service decisions and closure |
| `SubmissionAuditor` | Metadata/history/audit only |
| `PrivacyOperator` | Verified case-specific DSR / legal-hold authority |

Rules:

- Reviewer and manager permissions require approved Department scope via the mapping tuple in §2.
- Each Decision Manager inherits its matching reviewer permissions **within the same mapped Department**.
- Multiple mapped tuples combine additively and never remove Department boundaries. Never combine every role with every Department appearing independently in the token.
- A user with different roles in different Departments receives only the authorized tuples.
- No super-admin application role.
- Azure/Entra administrator status does not grant business access.
- Business owner approves role and scope; Entra admin applies group assignment; deployment review versions the mapping (**D-16**).
- Quarterly access review and immediate offboarding with session revocation.

Authorities:

| Role | May | Must not |
| ---- | --- | -------- |
| `CareerReviewer` | Read scoped Clean Career Applications; download Clean CV; read history; `Submitted → UnderReview`; `UnderReview → Shortlisted` | Final accept/reject; non-Clean access; other Departments |
| `CareerDecisionManager` | Reviewer authority plus Career rejection and acceptance transitions below | Non-Clean access; other Departments; scanner override |
| `ServiceRequestReviewer` | Read scoped Clean Service Requests; download Clean attachments; read history; `Submitted → InReview`; `InReview → NeedsInformation`; `NeedsInformation → InReview` | Reject/accept/close unless also Decision Manager; non-Clean access |
| `ServiceRequestDecisionManager` | Reviewer authority plus Service rejection, acceptance, and closure (`Accepted → Closed` only) | Non-Clean access; scanner override; treat `Rejected` as closable |
| `SubmissionAuditor` | Metadata, history, and audit across assigned scope | File download; transitions |
| `PrivacyOperator` | Verified DSR/legal-hold runbook actions | Ordinary business workflow; unauthenticated deletion |

No human `SecurityOperator` role at launch. Defender / the scan processor is authoritative. **No person can mark a file or submission Clean** to override a scanner result.

### 2. Department-scope authority (locked)

Immutable Entra security-group **object IDs** are the Department-scope authority. Group display names are descriptive only. Do not invent live group names or object IDs.

The Internal Host receives an environment-specific, deployment-reviewed mapping of:

```text
(groupObjectId, applicationRole, departmentId)
```

- `departmentId` is the stable internal Department ID.
- Direct user-to-application-role assignment is prohibited.
- Role/scope access is granted only through mapped **non-nested** security groups. Nested groups are prohibited.
- The access token must contain the expected application role **and** the mapped group object ID.
- Missing group claims fail closed.
- Unknown group IDs fail closed.
- Group-claim overage fails closed at launch.
- No on-demand Microsoft Graph fallback at initial launch.
- Authorization evaluates the **exact mapped tuple**.
- Mapping changes require business-owner approval, Entra administrator implementation, deployment review, versioned mapping evidence, and an audit record.
- Quarterly access-review evidence contains mapping version, Entra group-membership export, and reviewer/manager approval.
- Removing group membership removes the corresponding Department scope.

### 3. Career Application transitions (locked launch matrix)

Statuses already persisted: `Submitted`, `UnderReview`, `Shortlisted`, `Accepted`, `Rejected`.

| From | To | Who | Reason |
| ---- | -- | --- | ------ |
| `Submitted` | `UnderReview` | `CareerReviewer` or `CareerDecisionManager` | Not required |
| `Submitted` | `Rejected` | `CareerDecisionManager` | Required code |
| `UnderReview` | `Shortlisted` | `CareerReviewer` or `CareerDecisionManager` | Not required |
| `UnderReview` | `Rejected` | `CareerDecisionManager` | Required code |
| `Shortlisted` | `Accepted` | `CareerDecisionManager` | Not required |
| `Shortlisted` | `Rejected` | `CareerDecisionManager` | Required code |

- `Accepted` and `Rejected` are terminal.
- No direct `Submitted` or `UnderReview` → `Accepted`.
- No backward transition and no reopen at launch.

Career rejection codes:

- `DoesNotMeetRequirements`
- `ExperienceMismatch`
- `AvailabilityMismatch`
- `OpportunityFilled`
- `DuplicateApplication`
- `Other`

### 4. Service Request transitions (locked launch matrix)

Statuses already persisted: `Submitted`, `Assigned`, `InReview`, `NeedsInformation`, `Accepted`, `Rejected`, `Closed`.

**`Assigned` remains a reserved persisted CHECK value.** It is hidden and unreachable at launch. Assignment is deferred. No launch command writes `Assigned`.

| From | To | Who | Reason |
| ---- | -- | --- | ------ |
| `Submitted` | `InReview` | `ServiceRequestReviewer` or `ServiceRequestDecisionManager` | Not required |
| `Submitted` | `Rejected` | `ServiceRequestDecisionManager` | Required code |
| `InReview` | `NeedsInformation` | `ServiceRequestReviewer` or `ServiceRequestDecisionManager` | Required code **and** short internal note |
| `NeedsInformation` | `InReview` | `ServiceRequestReviewer` or `ServiceRequestDecisionManager` | Not required |
| `NeedsInformation` | `Rejected` | `ServiceRequestDecisionManager` | Required code |
| `InReview` | `Accepted` | `ServiceRequestDecisionManager` | Not required |
| `InReview` | `Rejected` | `ServiceRequestDecisionManager` | Required code |
| `Accepted` | `Closed` | `ServiceRequestDecisionManager` | Required closure code |

- `Rejected` is terminal. `Closed` is terminal.
- **Only** `Accepted → Closed` is a closure transition. There is **no** `Rejected → Closed` path.
- `Accepted` only moves to `Closed`.
- No reopen at launch.

Service rejection codes:

- `OutOfScope`
- `InsufficientCapacity`
- `UnsupportedTimeline`
- `DuplicateRequest`
- `UnableToProceed`
- `Other`

Needs-information codes:

- `RequirementsUnclear`
- `MissingTechnicalDetails`
- `MissingEventDetails`
- `MissingMarketingDetails`
- `Other`

Closure codes:

- `ConvertedToProject`
- `RequesterDeclined`
- `NoFurtherAction`
- `Other`

### 5. Reason and note rules (locked)

- Required transitions require an allowlisted `reason_code`.
- `NeedsInformation` requires a short internal `reason_note` in addition to the code.
- `Other` requires a `reason_note`.
- Notes: normalized plain text, maximum **500** characters, internal only.
- No sensitive, discriminatory, credential, or file-content notes.

### 6. Minimum inbox (locked target requirements)

Include before either public submission switch may be enabled:

- Paginated lists.
- Filters by type, Department, status, opportunity, service, and date range.
- Exact reference-code search (not substring name/email search).
- Normalized detail view.
- Clean-file metadata and mediated download.
- Current status and `workflow_version`.
- Complete append-only history (concrete per-aggregate tables with §8 fields).
- Single-record transitions using `expectedVersion` and `operation_id`.
- Actor tenant ID, object ID, authorizing role, scope-group ID, Department ID, timestamp, reason code, and note.
- Cross-Department access denied by the Internal API (default deny; exact mapping tuple).
- Clean-file downloads streamed through the Internal API with `Cache-Control: no-store`, safe attachment disposition, and audit.
- No Blob URLs, storage keys, or SAS in UI or email.
- Auditor cannot download.
- Business reviewers cannot access non-Clean records.
- No person can override scanner results.

Only submissions with submission-level `Clean` and a non-null `business_status` are reviewer-visible. `PendingScan`, `SecurityRejected`, and `ScanFailed` stay out of the business inbox.

### 7. Transition processing (locked)

1. Validate identity and the exact `(groupObjectId, applicationRole, departmentId)` tuple.
2. Validate security status is Clean and current business status.
3. Require `expectedVersion` (canonical concurrency contract). Missing value is a validation error. Do **not** require HTTP ETag at launch.
4. Validate transition, `reason_code`, and `reason_note`.
5. Atomically update the aggregate (`workflow_version = expectedVersion + 1`) and append one concrete history row, using an aggregate-ID/current-version predicate.
6. Persist the §8 actor fields. The server selects the least-privileged applicable role; it never trusts a client-supplied role. Display name/email are snapshots only (**D-16**).
7. Return the new status and `version_after`.

- Stale `expectedVersion` returns `409`.
- `operation_id` (UUIDv4, unique per aggregate/history owner) prevents duplicated transition/history processing.
- Status update and history append remain one transaction.
- Failure, stale, or duplicate operations leave no partial status/history.
- Denied attempts go to security telemetry, not business history.

### 8. Mandatory incremental audit and concurrency schema (locked target)

The additive workflow migrations are applied before the minimum internal inbox can be enabled. Never edit `20260815221658_AddSubmissionFoundation`.

Both aggregates require:

```text
workflow_version bigint
```

- Initial value `0`.
- Increment exactly once per successful business transition.

Both concrete history tables require these **target** fields (in addition to existing PK, FK, previous/new business status, `changed_at`, and correlation ID):

| Field | Rule |
| ----- | ---- |
| `actor_type` | Allowlist `User`, `System` |
| `actor_tenant_id` | UUID-compatible; required for `User` |
| `actor_object_id` | UUID-compatible; required for `User` |
| `actor_application_role` | Exact D-18 role that authorized this transition; server-selected |
| `actor_scope_group_id` | UUID-compatible mapped group object ID; required for `User` |
| `actor_department_id` | UUID-compatible Department ID; required for `User` |
| `actor_display_name_snapshot` | Optional display name/email snapshot only |
| `reason_code` | Applicable D-18 allowlist when the transition requires a code |
| `reason_note` | Normalized plain text, maximum 500 characters |
| `operation_id` | UUIDv4; unique per aggregate/history owner |
| `version_before` | `workflow_version` before the transition |
| `version_after` | `workflow_version` after the transition |

User transitions require tenant ID, object ID, authorizing role, and Department
ID. A scope-group ID is recorded when supplied by the authenticated workload;
INT-19's globally authorized CEO path does not invent a Department grant.
System transitions use the documented system identity and cannot impersonate a
user. Existing correlation-ID semantics remain intact. Foundation
`reviewer_subject` / `reviewer_display_snapshot` may be retained for
already-persisted system rows; launch writes use the target columns.

The migrations, handlers, protected Website endpoints, and Internal proxy are implemented. Portal UI, live Entra mappings, and provider evidence remain release gates.

### 9. Explicit launch exclusions (deferred)

- Assignment (including any assignee column).
- Bulk actions.
- Editing submitted data.
- Administrative correction.
- Portal deletion (DSR deletion is the **D-15** runbook).
- Reopen.
- Public lookup or public accounts.
- Name / email / free-text search.
- CSV / mass export.
- Analytics dashboards.
- Automatic status-update email to the requester.
- Additional requester uploads after acceptance.

The acceptance receipt remains the only automatic requester email. `NeedsInformation` communication is manual through an approved mailbox; mailbox contents are not imported and cannot reset D-15 retention clocks or the Service Request inactivity-alert clock.

## Classification

| Item | Classification |
| ---- | -------------- |
| Six application roles, mapping tuple, launch transition matrix, reason codes, inbox + audit fields + `workflow_version` / `expectedVersion` / `operation_id` | Locked architecture requirement and non-waivable production prerequisite (minimum inbox) |
| Incremental history/concurrency migration, protected Website/Internal API, Entra group mapping values, CA | API and migration implemented; live identity values/CA and portal UI remain gated by **D-16** |
| Assignment, reopen, correction, portal deletion, bulk, search/export, auto status email | Deferred feature requiring a future owner decision |
| Status-history tables and CHECK allowlists including reserved `Assigned`; foundation `reviewer_subject` | Already implemented foundation; insufficient for launch without §8 |

## Consequences

- D-13 minimum inbox now explicitly includes authorized status transitions, immutable actor identity, concrete history, `expectedVersion` concurrency, and audit.
- Public enablement cannot treat “list-only inbox without transitions” as sufficient.
- Service Request `Assigned` must not appear in launch UI or commands.
- `Rejected` remains terminal; only `Accepted → Closed`.
- Privacy Operator does not replace the D-15 runbook at launch.

## Related

- [`D-13-INTERNAL-BOUNDARY.md`](D-13-INTERNAL-BOUNDARY.md)
- [`D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`](D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md)
- [`INTERNAL_SUBMISSION_SYSTEM.md`](../INTERNAL_SUBMISSION_SYSTEM.md)
- [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §7.5–§7.7, §15.4
- [`DATA_MODEL.md`](../DATA_MODEL.md)
