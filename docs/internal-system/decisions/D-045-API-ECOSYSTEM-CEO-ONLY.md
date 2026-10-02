# D-045 — API Ecosystem CEO-only authority

- Status: **Accepted / owner-directed**
- Date: 2026-10-02
- Owner: Identity
- Related: [D-028](D-028-IDENTITY-VS-ORGANIZATION.md), [D-029](D-029-IDENTITY-MODULE-RATIFICATION.md), [D-042](D-042-COMMITTEE-PERMISSIONS.md)

## Decision

The API Ecosystem / Secret Management surface is restricted to the active CEO. This covers every operation under
`/api/internal/v1/secrets`: list, detail, audit history, create with one-time secret reveal, rotate with one-time secret
reveal, and revoke.

The authority comes only from an active `CEO` role assignment resolved from trusted Organization data. Global
`Administration`, `HeadOfDepartment`, `Employee`, Administration Committee membership, and effective committee
permissions do not grant access. In particular, `Credentials.Administer` remains limited to suspending or restoring
eligible employee credentials under D-042; it does not grant API Ecosystem access and cannot be used to delegate this
CEO-only authority.

The frontend hides the `/services/api-ecosystem` navigation and page from non-CEO employees, but backend authorization
is authoritative. Anonymous callers receive 401; authenticated non-CEO and inactive callers receive 403.

## Boundaries

- This decision does not alter machine-client authentication or scope enforcement.
- It does not change the separate Main Website control panel endpoints ratified by D-039.
- It changes no table, write owner, constraint, index, or migration.
