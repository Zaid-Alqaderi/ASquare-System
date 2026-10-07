/** Backend `EmploymentStatus`. These are the only values `/me` and the Employment Portal send. */
export const EMPLOYMENT_STATUSES = [
  "PendingOnboarding",
  "Active",
  "Deactivated",
] as const;
export type EmploymentStatus = (typeof EMPLOYMENT_STATUSES)[number];

/** Backend `Gender` (on `Employee`). */
export const GENDERS = ["Female", "Male"] as const;
export type Gender = (typeof GENDERS)[number];

/** Backend `RoleCodes`. */
export const ROLE_CODES = [
  "CEO",
  "Administration",
  "HeadOfDepartment",
  "Employee",
] as const;
export type RoleCode = (typeof ROLE_CODES)[number];

export interface EmploymentListQuery {
  page?: number;
  pageSize?: number;
  status?: EmploymentStatus;
  departmentId?: string;
  roleCode?: RoleCode;
  search?: string;
}

export interface EmploymentListItem {
  id: string;
  employeeNumber: string;
  displayName: string;
  workEmail: string;
  gender: Gender;
  employmentStatus: EmploymentStatus;
  currentJobTitle: string | null;
  currentDepartmentId: string | null;
  currentDepartmentCode: string | null;
  activeRoleCodes: string[];
  rowVersion: string;
}

export interface EmploymentListResult {
  items: EmploymentListItem[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface EmploymentJobAssignment {
  id: string;
  jobTitle: string;
  startedAt: string;
  endedAt: string | null;
  changeReason: string;
  assignedByEmployeeId: string;
  createdAt: string;
}

export interface EmploymentDepartmentMembership {
  id: string;
  departmentId: string;
  departmentCode: string | null;
  departmentDisplayName: string | null;
  startedAt: string;
  endedAt: string | null;
  assignedByEmployeeId: string;
  changeReason: string | null;
  createdAt: string;
}

export interface EmploymentRoleAssignment {
  id: string;
  roleId: string;
  roleCode: string;
  roleDisplayName: string | null;
  scopeDepartmentId: string | null;
  startedAt: string;
  endedAt: string | null;
  assignedByEmployeeId: string;
  reason: string | null;
  createdAt: string;
}

export interface EmploymentCommitteeMembership {
  id: string;
  organizationalGroupId: string;
  groupCode: string | null;
  groupDisplayName: string | null;
  startedAt: string;
  endedAt: string | null;
  assignedByEmployeeId: string;
  reason: string | null;
  createdAt: string;
}

export interface EmploymentStatusHistoryEntry {
  id: string;
  previousStatus: EmploymentStatus;
  newStatus: EmploymentStatus;
  reason: string | null;
  changedByEmployeeId: string;
  changedAt: string;
  operationId: string;
}

export interface EmploymentStrike {
  id: string;
  reason: string;
  issuedByEmployeeId: string;
  issuedAt: string;
}

export interface EmploymentChangeSet {
  id: string;
  operationType: string;
  performedByEmployeeId: string;
  reason: string | null;
  performedAt: string;
  correlationId: string;
}

export interface EmploymentDetail {
  id: string;
  employeeNumber: string;
  displayName: string;
  workEmail: string;
  gender: Gender;
  employmentStatus: EmploymentStatus;
  hiredAt: string;
  activatedAt: string | null;
  deactivatedAt: string | null;
  createdAt: string;
  updatedAt: string;
  rowVersion: string;
  hasActiveIdentityCredential: boolean;
  currentJob: EmploymentJobAssignment | null;
  currentDepartment: EmploymentDepartmentMembership | null;
  jobHistory: EmploymentJobAssignment[];
  departmentHistory: EmploymentDepartmentMembership[];
  roleHistory: EmploymentRoleAssignment[];
  committeeHistory: EmploymentCommitteeMembership[];
  statusHistory: EmploymentStatusHistoryEntry[];
  changeSets: EmploymentChangeSet[];
  strikes: EmploymentStrike[];
}

export interface EmploymentRoleAssignmentInput {
  roleCode: RoleCode;
  scopeDepartmentId?: string | null;
}

/**
 * Body of `POST /employment/employees`. There is no first/last name: the backend stores one `displayName`.
 * The employee number is assigned by the backend; it is not part of the request.
 */
export interface EmploymentCreateInput {
  displayName: string;
  workEmail: string;
  gender: Gender;
  /** ISO-8601 timestamp. */
  hiredAt: string;
  jobTitle: string;
  departmentId?: string | null;
  initialRoleAssignments: EmploymentRoleAssignmentInput[];
  reason: string;
}

/** At least one of `displayName` / `workEmail` must be present (backend rule). */
export interface EmploymentPatchInput {
  rowVersion: string;
  displayName?: string;
  workEmail?: string;
  reason: string;
}

export interface EmploymentLifecycleInput {
  rowVersion: string;
  reason: string;
}

export interface EmploymentReactivateInput {
  rowVersion: string;
  jobTitle: string;
  departmentId?: string | null;
  roleAssignments: EmploymentRoleAssignmentInput[];
  reason: string;
}

export interface EmploymentPromoteInput {
  rowVersion: string;
  jobTitle: string;
  reason: string;
}

export interface EmploymentTransferInput {
  rowVersion: string;
  departmentId: string;
  reason: string;
}

export interface EmploymentAssignRoleInput {
  rowVersion: string;
  roleCode: RoleCode;
  scopeDepartmentId?: string | null;
  departmentId?: string | null;
  reason: string;
}

export interface EmploymentAssignCommitteeInput {
  rowVersion: string;
  organizationalGroupId: string;
  reason: string;
}

/**
 * Idempotency identifiers the backend requires as headers. `X-Correlation-Id` goes on every mutation,
 * `X-Operation-Id` only on create / activate / deactivate / reactivate; replaying the same ids replays the same result.
 */
export interface EmploymentMutationIds {
  correlationId: string;
  operationId: string;
}

/** `X-Activation-Email` on a hire: `Sent`, or `NotSent` (use the resend route). `null` if the header was absent. */
export type ActivationEmailOutcome = "Sent" | "NotSent";

export interface EmploymentCreateResult {
  employee: EmploymentDetail;
  activationEmail: ActivationEmailOutcome | null;
}

/** One entry of the backend permission catalog (D-042). */
export interface PermissionDefinition {
  code: string;
  module: string;
  displayName: string;
  description: string;
}

export interface CommitteeSummary {
  id: string;
  code: string;
  displayName: string;
  description: string | null;
  isActive: boolean;
  isSystem: boolean;
  permissionCodes: string[];
  activeMemberCount: number;
  createdAt: string;
  updatedAt: string;
  rowVersion: string;
}

export interface CommitteeMember {
  membershipId: string;
  employeeId: string;
  employeeNumber: string;
  displayName: string;
  employmentStatus: EmploymentStatus;
  startedAt: string;
  assignedByEmployeeId: string;
  reason: string | null;
  memberPermissionCodes: string[];
  effectivePermissionCodes: string[];
}

export interface CommitteePermissionGrantHistoryEntry {
  id: string;
  membershipId: string | null;
  permissionCode: string;
  grantedAt: string;
  grantedByEmployeeId: string;
  revokedAt: string | null;
  revokedByEmployeeId: string | null;
}

export interface CommitteeDetail {
  id: string;
  code: string;
  displayName: string;
  description: string | null;
  isActive: boolean;
  isSystem: boolean;
  permissionCodes: string[];
  members: CommitteeMember[];
  permissionHistory: CommitteePermissionGrantHistoryEntry[];
  createdAt: string;
  updatedAt: string;
  rowVersion: string;
}

export interface CommitteeCreateInput {
  displayName: string;
  description?: string | null;
  permissionCodes: string[];
}

export interface CommitteeUpdateInput {
  rowVersion: string;
  displayName: string;
  description?: string | null;
}

export interface CommitteePermissionsInput {
  rowVersion: string;
  permissionCodes: string[];
}

export interface CommitteeMemberAddInput {
  employeeId: string;
  reason: string;
}

export interface CommitteeMemberRevokeInput {
  reason: string;
}

/** One active committee membership and what it grants the employee (D-042). */
export interface EmployeeCommitteeAccess {
  committeeId: string;
  code: string;
  displayName: string;
  /** An inactive committee is listed but grants nothing. */
  isActive: boolean;
  isSystem: boolean;
  committeeRowVersion: string;
  membershipId: string;
  startedAt: string;
  committeePermissionCodes: string[];
  memberPermissionCodes: string[];
}

/** `GET /api/v1/employment/employees/{id}/permissions`. */
export interface EmployeePermissionBreakdown {
  employeeId: string;
  effectivePermissionCodes: string[];
  committees: EmployeeCommitteeAccess[];
}

/** `GET /api/v1/organization/me/permissions`. UI gating only; the backend enforces every rule itself. */
export interface MyActiveRole {
  roleCode: string;
  scopeDepartmentId: string | null;
}

export interface MyPermissions {
  employeeId: string;
  permissions: string[];
  roleCodes: string[];
  activeDepartmentId: string | null;
  roles: MyActiveRole[];
  organizationalGroupCodes: string[];
}
