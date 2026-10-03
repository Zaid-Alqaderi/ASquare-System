# D-048 — Manual Acceptance Authority and Workflow Amendments

- Status: **Accepted / owner-directed implementation**
- Date: 2026-10-02
- Owners: Organization, Calendar, Projects, Task Management, Profiles, Reports, frontend integration
- Supersedes: the conflicting Administration-count, Administration Calendar-authority, and CEO report-terminal rules in D-002, D-009, D-015, and D-047

## Context

Manual role-based acceptance testing exposed gaps between the intended operating model and the implemented UI/application rules. The owner clarified that global Administration holders can create and manage every Calendar type, CEO reports cascade downward, and Administration role assignments no longer have a fixed count limit.

## Decisions

1. An active global `Administration` role holder may create, view, edit, reschedule, cancel, and archive every Calendar entry type across departments. Validation, concurrency, and auditing remain mandatory.
2. A `HeadOfDepartment` may create a schema-backed Project only for the Head's active department. The owner must be an active member of that department, and the creating Head is added as a Project manager when not already the owner.
3. CEO and active global Administration holders may create Tasks for any active employee. Heads may create Tasks only for active employees in their own active department scope. The UI derives the selectable people from the active employee directory and applies those filters automatically.
4. Assigning `Employee` or `HeadOfDepartment` may establish a missing active department membership in the same audited operation. An existing active department is never silently changed; transfer remains a separate operation. A global Administration or CEO holder may also hold `Employee` without a department.
5. Active `Administration` role assignments have no fixed holder-count limit. Administration remains global and departmentless; Administration Committee membership remains explicit and independent.
6. Upward report routing remains Employee to Head, Head to Administration plus CEO, and Administration/committee to CEO. A CEO-authored report routes downward through populated stages: all active global Administration holders, then all active Heads, then regular active Employees. Every recipient in a stage must approve before advancing. A return at any stage returns the report to the CEO author, preserves the immutable recipient history, and exposes the latest return comment in list and detail UI.
7. The committee permission catalog was audited against all implemented permission checks. Every referenced permission is already present in the code-owned catalog, so no permission code or migration is added.
8. Development account provisioning must also idempotently provision the Profiles-owned empty profile record. This makes active seeded accounts available in employee-directory-backed Task assignee and Project owner controls without transferring profile write ownership to Identity.

## Physical impact

- `report_recipients.recipient_kind` additionally permits `Employee` through additive migration `20261002193015_ExtendReportRecipientCascade`.
- No schema change is needed for the Administration-holder limit because the removed cap was application-only.
- No earlier migration is rewritten.
