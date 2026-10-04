# D-046 — Careers Management and Committee Permission

- Status: **Accepted / owner-directed implementation**
- Date: 2026-10-02
- Owner: Careers
- Amends: [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md), [D-042](D-042-COMMITTEE-PERMISSIONS.md)
- Related: [D-026](D-026-WEBSITE-SOT-IN-INTERNAL-DATABASE.md), [D-027](D-027-WEBSITE-MODULE-OWNERSHIP-REFACTOR.md), [D-036](D-036-PUBLIC-SITE-UI-AND-SUBMISSIONS-REVIEW.md), [D-049](D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md)

## Decision

1. Careers is the sole runtime writer of `career_opportunities` and `opportunity_skills`. The public website remains
   read-only and receives open opportunities through `GET /api/v1/career-opportunities`.
2. The internal Careers screen exposes an **Add career opportunity** action. Its create-and-publish operation is
   atomic: a successful response stores `status = 'Open'` and `published_at` and is therefore eligible for the public
   website immediately. No public form is moved into the internal application.
3. Baseline authority is active CEO or active global Administration for every department and an active `HeadOfDepartment` only for the Head's
   matching active department. Active employees holding the additive `Careers.ManageAll` permission may manage every
   department. Administration Committee membership by itself still grants no Careers authority.
4. `Careers.ManageAll` is added to the D-042 code-owned permission catalog. Organization remains sole writer of the
   permission and grant tables; Careers only reads effective permission codes from
   `CurrentEmployeeAuthorizationContext`.
5. Creation is allowed only for an Organization department that has a published, non-archived Website.Content
   department page with a published revision. This preserves the public query's existing visibility dependency and
   prevents a successful internal operation from producing an invisible public opportunity.

## Existing physical input contract

No Careers table or column is added. The existing Careers physical model requires:

| Input | Rule |
|---|---|
| `department_id` | Existing Organization department; must also satisfy the published Website.Content dependency above |
| `title` | Required, trimmed, 1–160 characters |
| `slug` | Required, unique, lowercase kebab-case, at most 100 characters |
| `summary` | Required, trimmed, 1–500 characters |
| `description` | Required, trimmed text |
| `engagement_type` | `internship`, `full-time`, `part-time`, or `contract` |
| `deadline` | Optional future `timestamptz`; UI converts the editor's local time to UTC |
| `display_order` | Integer greater than or equal to zero |
| skills | Zero to 50 unique, trimmed names; each is 1–120 characters and receives an ordered `display_order` |

The server supplies UUIDs, `status = 'Open'`, `published_at`, `created_at`, and `updated_at`. A successful mutation and
its `CareerOpportunityPublished` Shared Audit event are saved in one transaction. A denied mutation writes a
privacy-safe `CareerOpportunityCreateDenied` audit event.

## Migration

`AddCareersManagementPermission` inserts only the `Careers.ManageAll` seeded permission row. It changes no Careers or
public-content table, constraint, index, foreign key, owner, DbContext, authentication handoff, or existing migration.
