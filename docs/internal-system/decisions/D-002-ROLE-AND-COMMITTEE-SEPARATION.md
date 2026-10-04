# D-002 — Role and Administration Committee Separation

- Status: Locked
- Date: 2026-08-31
- Owners: Authorization foundation and Shared Organization

## Decision

Security roles and organizational-group memberships are separate authoritative assignments.

The Administration Committee is represented by `organizational_groups` and dated `organizational_group_memberships`. Committee membership is not inferred from `HeadOfDepartment` or `Administration` roles.

## Consequences

- The three Heads may be committee members without receiving the global `Administration` role.
- Global administrators receive the `Administration` role, may have no department, and have no fixed holder-count limit (as amended by D-048).
- Submission visibility and client-meeting access check explicit committee membership.
- Temporary committee vacancies are permitted.
- Role and committee changes may occur in one CEO transaction but remain separate writes and histories.
- Under [D-042](D-042-COMMITTEE-PERMISSIONS.md), any number of committees may exist and carry additive permissions; the Administration Committee is a system committee whose named rules are unchanged, and roles still never imply committee membership.
- Under [D-015](D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), Employment Portal may change Administration Committee membership only through an Organization-owned application contract; Shared Organization remains the sole write owner of `organizational_groups` and `organizational_group_memberships`.
