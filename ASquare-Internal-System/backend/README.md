# A.Square Internal System backend

This is a standalone ASP.NET Core 10 modular monolith. It is intentionally separate from
`ASquare-Main-Website/backend` and uses a distinct `InternalSystem` PostgreSQL connection.

Feature 9 contains Task Management, Feature 10 contains the Files Repository with its private
Blob-storage foundation, Feature 11 contains the CEO-only Employment Portal, and Feature 12
contains the Vendor Directory. All APIs require the authentication owner's external-subject identity
handoff. The host resolves that subject through the `employee_identity_links` table; it does not
accept a local employee ID claim as a production identity mechanism. The `X-ASQ-Employee-Id`
header is available only in Development with the explicit test opt-in, and is still mapped through
a development identity link. Roles, active status, department membership, Head scope, Employment
Portal CEO authorization, Events scope, and Administration Committee membership are resolved from
PostgreSQL rather than accepted from the client.

## Configuration

Supply `ConnectionStrings__InternalSystem` through the environment or another secret-aware
configuration provider. Configure `FileStorage:ServiceUri`, `FileStorage:AccountName`, the private
Blob container, and `FileStorage:AdministrationCommitteeCode` for Azure-backed Files Repository
operation. `UseDevelopmentEmulator` is development-only. The default
100 MiB maximum is a technical resource-safety default, not a product requirement; the product
documents do not specify a business file-size or format allow-list.

The production malware-scanning provider is deliberately not selected. Production registration
fails closed until an approved `IFileScanner` adapter is supplied. Development/test clean-scan
behavior requires the explicit `AllowDevelopmentCleanScan` opt-in.

## API assumptions

The source documents define behavior but not route names or request shapes. The initial contract
is therefore intentionally small and versioned:

- `GET /api/v1/files?includeArchived=false&departmentId={departmentId}`
- `GET /api/v1/files/{repositoryFileId}?includeArchived=false`
- `GET /api/v1/files/{repositoryFileId}/versions?includeArchived=false`
- `POST /api/v1/files` (multipart: `file`, required `visibilityScope`, optional `displayName`, `description`)
- `PATCH /api/v1/files/{repositoryFileId}` (rename/description plus `rowVersion`)
- `POST /api/v1/files/{repositoryFileId}/replace` (multipart: `file`, `rowVersion`)
- `POST /api/v1/files/{repositoryFileId}/archive` (body: `rowVersion`)
- `POST /api/v1/files/{repositoryFileId}/restore` (body: `rowVersion`)
- `GET /api/v1/files/{repositoryFileId}/download?versionId={versionId}`

No Public Website API call is required by Feature 10, so no undocumented cross-system endpoint
has been invented.

Task Management uses `/api/v1/tasks`:

- `GET /api/v1/tasks?includeArchived=false`
- `GET /api/v1/tasks/{taskId}?includeArchived=false`
- `POST /api/v1/tasks`
- `PATCH /api/v1/tasks/{taskId}` (metadata plus `rowVersion`)
- `POST /api/v1/tasks/{taskId}/cancel`
- `POST /api/v1/tasks/{taskId}/archive`
- `POST /api/v1/tasks/{taskId}/restore`
- `POST /api/v1/tasks/{taskId}/assignments/{assignmentId}/accept|reject|start|complete`
- `POST /api/v1/tasks/{taskId}/assignments/{assignmentId}/replace|withdraw`

Assignment mutations require a valid `X-Operation-Id` for idempotency and use per-assignment
optimistic concurrency. Regular employees see only their assignments; Heads see tasks using the
historical assignee-department snapshot and cannot manage cross-department tasks. Rejection
reasons, append-only assignment status history, audit events, and derived workflow/timeline status
are enforced by the application and database model.

Employment Portal uses `/api/v1/employment` and is restricted to the active CEO:

- `GET /api/v1/employment/employees`
- `GET /api/v1/employment/employees/{employeeId}`
- `POST /api/v1/employment/employees` (creates a pending-onboarding employee)
- `POST /api/v1/employment/employees/{employeeId}/activate|deactivate|reactivate`
- `POST /api/v1/employment/employees/{employeeId}/promote`
- `POST /api/v1/employment/employees/{employeeId}/transfer`
- `POST /api/v1/employment/employees/{employeeId}/department/revoke`
- `POST /api/v1/employment/employees/{employeeId}/roles`
- `POST /api/v1/employment/employees/{employeeId}/roles/{roleCode}/revoke`
- `POST /api/v1/employment/employees/{employeeId}/committee-memberships`
- `POST /api/v1/employment/employees/{employeeId}/committee-memberships/{organizationalGroupId}/revoke`
- `POST /api/v1/employment/ceo/handover`

Mutation requests require `X-Operation-Id`, use the employee `rowVersion` for optimistic
concurrency, and may include `X-Correlation-Id`. New employees remain `PendingOnboarding` until
the authentication owner creates an active `employee_identity_links` row; the internal backend
does not store passwords or create external login credentials. Deactivation ends active job,
department, role, and committee assignments without deleting their history. Promotions, transfers,
role changes, committee changes, CEO handover, status history, employment change sets, and audit
events are persisted together as an atomic operation.

Vendor Directory uses `/api/v1/vendors`:

- `GET /api/v1/vendors?includeArchived=false`
- `GET /api/v1/vendors/{vendorId}`
- `POST /api/v1/vendors`
- `PUT /api/v1/vendors/{vendorId}` (vendor fields plus normalized contacts, service offerings, and links)
- `POST /api/v1/vendors/{vendorId}/archive`
- `POST /api/v1/vendors/{vendorId}/restore`

Active Events employees, active Administration Committee members, and the CEO can view vendors.
Only the Events Head and CEO can create, update, archive, or restore them. Vendor links must be
HTTPS URLs, and each vendor can have at most one primary contact. Vendor records are archived
instead of deleted; child collections are reconciled during an authorized update under the vendor's
optimistic-concurrency row version.

## Database status

The EF model and PostgreSQL mappings are present for the shared employee/identity/role/department
foundation, append-only audit envelope, stored objects, repository files, immutable versions,
download audit, file visibility scopes and department associations, tasks, independent assignments, append-only assignment status history, Employment
Portal job, department, role, committee, status-history, and change-set records, and Vendor
Directory vendors with normalized contacts, service offerings, and HTTPS links.
Repository rows with a null visibility scope are treated as pre-extension records and fail closed
for reads until a migration assigns an explicit visibility policy.
Archived task and file reads fail closed behind pending policies because those requirements do not
define the archive-view actor rule; authorized Vendor Directory viewers may request archived vendors.
No EF Core migrations have been created or applied because the authoritative
data model requires schema reconciliation and physical-model approval first. In particular, the
database owner still needs to approve the canonical task indexes/constraints, the rule limiting
active Head assignments per department, role/department seed data, committee-group seed data, and
the production authentication-owner identity-link workflow. Vendor authorization assumes the
configured `Events` department and `AdministrationCommittee` group codes until canonical seed data
is approved.

Build and unit tests:

```text
dotnet build backend/A.Square.InternalSystem.slnx
dotnet test backend/A.Square.InternalSystem.slnx
```
