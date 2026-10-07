import { InternalApiIntegrityError } from "../errors/api.errors";
import {
  isRecord,
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import {
  EMPLOYMENT_STATUSES,
  GENDERS,
  type EmploymentChangeSet,
  type EmploymentCommitteeMembership,
  type EmploymentDepartmentMembership,
  type EmploymentDetail,
  type EmploymentJobAssignment,
  type EmploymentListItem,
  type EmploymentListResult,
  type EmploymentRoleAssignment,
  type EmploymentStatus,
  type EmploymentStatusHistoryEntry,
  type EmploymentStrike,
  type Gender,
  type CommitteeDetail,
  type CommitteeMember,
  type CommitteePermissionGrantHistoryEntry,
  type CommitteeSummary,
  type EmployeeCommitteeAccess,
  type EmployeePermissionBreakdown,
  type MyPermissions,
  type PermissionDefinition,
} from "../types/employment.types";

/** Accepts exactly the backend's `EmploymentStatus` strings; anything else is a contract violation. */
export function parseEmploymentStatus(value: unknown): EmploymentStatus {
  if (
    typeof value === "string" &&
    (EMPLOYMENT_STATUSES as readonly string[]).includes(value)
  ) {
    return value as EmploymentStatus;
  }

  throw new InternalApiIntegrityError("Employment status was not recognized.");
}

/** Accepts exactly the backend's `Gender` strings ("Female" / "Male"); anything else is a contract violation. */
export function parseGender(value: unknown): Gender {
  if (typeof value === "string" && (GENDERS as readonly string[]).includes(value)) {
    return value as Gender;
  }

  throw new InternalApiIntegrityError("Gender was not recognized.");
}

function record(value: unknown, what: string): Record<string, unknown> {
  if (!isRecord(value)) {
    throw new InternalApiIntegrityError(`${what} was not an object.`);
  }
  return value;
}

function nullableRecord(value: unknown): Record<string, unknown> | null {
  return value === null || value === undefined
    ? null
    : record(value, "Nested item");
}

function parseJob(value: unknown): EmploymentJobAssignment {
  const v = record(value, "Job assignment");
  return {
    id: requireGuid(v.id, "id"),
    jobTitle: requireString(v.jobTitle, "jobTitle"),
    startedAt: requireString(v.startedAt, "startedAt"),
    endedAt: requireNullableString(v.endedAt, "endedAt"),
    changeReason: requireNullableString(v.changeReason, "changeReason") ?? "",
    assignedByEmployeeId: requireGuid(
      v.assignedByEmployeeId,
      "assignedByEmployeeId",
    ),
    createdAt: requireString(v.createdAt, "createdAt"),
  };
}

function parseDepartment(value: unknown): EmploymentDepartmentMembership {
  const v = record(value, "Department membership");
  return {
    id: requireGuid(v.id, "id"),
    departmentId: requireGuid(v.departmentId, "departmentId"),
    departmentCode: requireNullableString(v.departmentCode, "departmentCode"),
    departmentDisplayName: requireNullableString(
      v.departmentDisplayName,
      "departmentDisplayName",
    ),
    startedAt: requireString(v.startedAt, "startedAt"),
    endedAt: requireNullableString(v.endedAt, "endedAt"),
    assignedByEmployeeId: requireGuid(
      v.assignedByEmployeeId,
      "assignedByEmployeeId",
    ),
    changeReason: requireNullableString(v.changeReason, "changeReason"),
    createdAt: requireString(v.createdAt, "createdAt"),
  };
}

function parseRole(value: unknown): EmploymentRoleAssignment {
  const v = record(value, "Role assignment");
  return {
    id: requireGuid(v.id, "id"),
    roleId: requireGuid(v.roleId, "roleId"),
    roleCode: requireString(v.roleCode, "roleCode"),
    roleDisplayName: requireNullableString(
      v.roleDisplayName,
      "roleDisplayName",
    ),
    scopeDepartmentId: requireNullableGuid(
      v.scopeDepartmentId,
      "scopeDepartmentId",
    ),
    startedAt: requireString(v.startedAt, "startedAt"),
    endedAt: requireNullableString(v.endedAt, "endedAt"),
    assignedByEmployeeId: requireGuid(
      v.assignedByEmployeeId,
      "assignedByEmployeeId",
    ),
    reason: requireNullableString(v.reason, "reason"),
    createdAt: requireString(v.createdAt, "createdAt"),
  };
}

function parseCommittee(value: unknown): EmploymentCommitteeMembership {
  const v = record(value, "Committee membership");
  return {
    id: requireGuid(v.id, "id"),
    organizationalGroupId: requireGuid(
      v.organizationalGroupId,
      "organizationalGroupId",
    ),
    groupCode: requireNullableString(v.groupCode, "groupCode"),
    groupDisplayName: requireNullableString(
      v.groupDisplayName,
      "groupDisplayName",
    ),
    startedAt: requireString(v.startedAt, "startedAt"),
    endedAt: requireNullableString(v.endedAt, "endedAt"),
    assignedByEmployeeId: requireGuid(
      v.assignedByEmployeeId,
      "assignedByEmployeeId",
    ),
    reason: requireNullableString(v.reason, "reason"),
    createdAt: requireString(v.createdAt, "createdAt"),
  };
}

function parseStatusHistory(value: unknown): EmploymentStatusHistoryEntry {
  const v = record(value, "Status history entry");
  return {
    id: requireGuid(v.id, "id"),
    previousStatus: parseEmploymentStatus(v.previousStatus),
    newStatus: parseEmploymentStatus(v.newStatus),
    reason: requireNullableString(v.reason, "reason"),
    changedByEmployeeId: requireGuid(
      v.changedByEmployeeId,
      "changedByEmployeeId",
    ),
    changedAt: requireString(v.changedAt, "changedAt"),
    operationId: requireGuid(v.operationId, "operationId"),
  };
}

function parseStrike(value: unknown): EmploymentStrike {
  const v = record(value, "Strike");
  return {
    id: requireGuid(v.id, "id"),
    reason: requireString(v.reason, "reason"),
    issuedByEmployeeId: requireGuid(v.issuedByEmployeeId, "issuedByEmployeeId"),
    issuedAt: requireString(v.issuedAt, "issuedAt"),
  };
}

/** Before/after snapshots are audit blobs the page does not render, so they are deliberately not carried. */
function parseChangeSet(value: unknown): EmploymentChangeSet {
  const v = record(value, "Change set");
  return {
    id: requireGuid(v.id, "id"),
    operationType: requireString(v.operationType, "operationType"),
    performedByEmployeeId: requireGuid(
      v.performedByEmployeeId,
      "performedByEmployeeId",
    ),
    reason: requireNullableString(v.reason, "reason"),
    performedAt: requireString(v.performedAt, "performedAt"),
    correlationId: requireGuid(v.correlationId, "correlationId"),
  };
}

function parseList<T>(
  value: unknown,
  field: string,
  parse: (item: unknown) => T,
) {
  return requireArray(value, field).map(parse);
}

export function parseEmploymentListItem(value: unknown): EmploymentListItem {
  const v = record(value, "Employment list item");
  return {
    id: requireGuid(v.id, "id"),
    employeeNumber: requireString(v.employeeNumber, "employeeNumber"),
    displayName: requireString(v.displayName, "displayName"),
    workEmail: requireString(v.workEmail, "workEmail"),
    gender: parseGender(v.gender),
    employmentStatus: parseEmploymentStatus(v.employmentStatus),
    currentJobTitle: requireNullableString(
      v.currentJobTitle,
      "currentJobTitle",
    ),
    currentDepartmentId: requireNullableGuid(
      v.currentDepartmentId,
      "currentDepartmentId",
    ),
    currentDepartmentCode: requireNullableString(
      v.currentDepartmentCode,
      "currentDepartmentCode",
    ),
    activeRoleCodes: parseList(v.activeRoleCodes, "activeRoleCodes", (code) =>
      requireString(code, "activeRoleCodes[]"),
    ),
    rowVersion: requireGuid(v.rowVersion, "rowVersion"),
  };
}

export function parseEmploymentListResult(
  payload: unknown,
): EmploymentListResult {
  const v = record(payload, "Employment list");
  return {
    items: parseList(v.items, "items", parseEmploymentListItem),
    page: requireNumber(v.page, "page"),
    pageSize: requireNumber(v.pageSize, "pageSize"),
    totalCount: requireNumber(v.totalCount, "totalCount"),
  };
}

export function parseEmploymentDetail(payload: unknown): EmploymentDetail {
  const v = record(payload, "Employment detail");
  const currentJob = nullableRecord(v.currentJob);
  const currentDepartment = nullableRecord(v.currentDepartment);
  return {
    id: requireGuid(v.id, "id"),
    employeeNumber: requireString(v.employeeNumber, "employeeNumber"),
    displayName: requireString(v.displayName, "displayName"),
    workEmail: requireString(v.workEmail, "workEmail"),
    gender: parseGender(v.gender),
    employmentStatus: parseEmploymentStatus(v.employmentStatus),
    hiredAt: requireString(v.hiredAt, "hiredAt"),
    activatedAt: requireNullableString(v.activatedAt, "activatedAt"),
    deactivatedAt: requireNullableString(v.deactivatedAt, "deactivatedAt"),
    createdAt: requireString(v.createdAt, "createdAt"),
    updatedAt: requireString(v.updatedAt, "updatedAt"),
    rowVersion: requireGuid(v.rowVersion, "rowVersion"),
    hasActiveIdentityCredential: requireBoolean(
      v.hasActiveIdentityCredential,
      "hasActiveIdentityCredential",
    ),
    currentJob: currentJob ? parseJob(currentJob) : null,
    currentDepartment: currentDepartment
      ? parseDepartment(currentDepartment)
      : null,
    jobHistory: parseList(v.jobHistory, "jobHistory", parseJob),
    departmentHistory: parseList(
      v.departmentHistory,
      "departmentHistory",
      parseDepartment,
    ),
    roleHistory: parseList(v.roleHistory, "roleHistory", parseRole),
    committeeHistory: parseList(
      v.committeeHistory,
      "committeeHistory",
      parseCommittee,
    ),
    statusHistory: parseList(
      v.statusHistory,
      "statusHistory",
      parseStatusHistory,
    ),
    changeSets: parseList(v.changeSets, "changeSets", parseChangeSet),
    strikes: parseList(v.strikes, "strikes", parseStrike),
  };
}

function parseCodes(value: unknown, field: string): string[] {
  return parseList(value, field, (code) => requireString(code, `${field}[]`));
}

export function parsePermissionDefinition(value: unknown): PermissionDefinition {
  const v = record(value, "Permission definition");
  return {
    code: requireString(v.code, "code"),
    module: requireString(v.module, "module"),
    displayName: requireString(v.displayName, "displayName"),
    description: requireString(v.description, "description"),
  };
}

export function parsePermissionCatalog(payload: unknown): PermissionDefinition[] {
  return parseList(payload, "permissions", parsePermissionDefinition);
}

export function parseCommitteeSummary(value: unknown): CommitteeSummary {
  const v = record(value, "Committee summary");
  return {
    id: requireGuid(v.id, "id"),
    code: requireString(v.code, "code"),
    displayName: requireString(v.displayName, "displayName"),
    description: requireNullableString(v.description, "description"),
    isActive: requireBoolean(v.isActive, "isActive"),
    isSystem: requireBoolean(v.isSystem, "isSystem"),
    permissionCodes: parseCodes(v.permissionCodes, "permissionCodes"),
    activeMemberCount: requireNumber(v.activeMemberCount, "activeMemberCount"),
    createdAt: requireString(v.createdAt, "createdAt"),
    updatedAt: requireString(v.updatedAt, "updatedAt"),
    rowVersion: requireGuid(v.rowVersion, "rowVersion"),
  };
}

export function parseCommitteeList(payload: unknown): CommitteeSummary[] {
  return parseList(payload, "committees", parseCommitteeSummary);
}

function parseCommitteeMember(value: unknown): CommitteeMember {
  const v = record(value, "Committee member");
  return {
    membershipId: requireGuid(v.membershipId, "membershipId"),
    employeeId: requireGuid(v.employeeId, "employeeId"),
    employeeNumber: requireString(v.employeeNumber, "employeeNumber"),
    displayName: requireString(v.displayName, "displayName"),
    employmentStatus: parseEmploymentStatus(v.employmentStatus),
    startedAt: requireString(v.startedAt, "startedAt"),
    assignedByEmployeeId: requireGuid(
      v.assignedByEmployeeId,
      "assignedByEmployeeId",
    ),
    reason: requireNullableString(v.reason, "reason"),
    memberPermissionCodes: parseCodes(
      v.memberPermissionCodes,
      "memberPermissionCodes",
    ),
    effectivePermissionCodes: parseCodes(
      v.effectivePermissionCodes,
      "effectivePermissionCodes",
    ),
  };
}

function parseGrantHistory(
  value: unknown,
): CommitteePermissionGrantHistoryEntry {
  const v = record(value, "Permission grant");
  return {
    id: requireGuid(v.id, "id"),
    membershipId: requireNullableGuid(v.membershipId, "membershipId"),
    permissionCode: requireString(v.permissionCode, "permissionCode"),
    grantedAt: requireString(v.grantedAt, "grantedAt"),
    grantedByEmployeeId: requireGuid(
      v.grantedByEmployeeId,
      "grantedByEmployeeId",
    ),
    revokedAt: requireNullableString(v.revokedAt, "revokedAt"),
    revokedByEmployeeId: requireNullableGuid(
      v.revokedByEmployeeId,
      "revokedByEmployeeId",
    ),
  };
}

export function parseCommitteeDetail(payload: unknown): CommitteeDetail {
  const v = record(payload, "Committee detail");
  return {
    id: requireGuid(v.id, "id"),
    code: requireString(v.code, "code"),
    displayName: requireString(v.displayName, "displayName"),
    description: requireNullableString(v.description, "description"),
    isActive: requireBoolean(v.isActive, "isActive"),
    isSystem: requireBoolean(v.isSystem, "isSystem"),
    permissionCodes: parseCodes(v.permissionCodes, "permissionCodes"),
    members: parseList(v.members, "members", parseCommitteeMember),
    permissionHistory: parseList(
      v.permissionHistory,
      "permissionHistory",
      parseGrantHistory,
    ),
    createdAt: requireString(v.createdAt, "createdAt"),
    updatedAt: requireString(v.updatedAt, "updatedAt"),
    rowVersion: requireGuid(v.rowVersion, "rowVersion"),
  };
}

function parseEmployeeCommitteeAccess(value: unknown): EmployeeCommitteeAccess {
  const v = record(value, "Employee committee access");
  return {
    committeeId: requireGuid(v.committeeId, "committeeId"),
    code: requireString(v.code, "code"),
    displayName: requireString(v.displayName, "displayName"),
    isActive: requireBoolean(v.isActive, "isActive"),
    isSystem: requireBoolean(v.isSystem, "isSystem"),
    committeeRowVersion: requireGuid(
      v.committeeRowVersion,
      "committeeRowVersion",
    ),
    membershipId: requireGuid(v.membershipId, "membershipId"),
    startedAt: requireString(v.startedAt, "startedAt"),
    committeePermissionCodes: parseCodes(
      v.committeePermissionCodes,
      "committeePermissionCodes",
    ),
    memberPermissionCodes: parseCodes(
      v.memberPermissionCodes,
      "memberPermissionCodes",
    ),
  };
}

export function parseEmployeePermissionBreakdown(
  payload: unknown,
): EmployeePermissionBreakdown {
  const v = record(payload, "Employee permission breakdown");
  return {
    employeeId: requireGuid(v.employeeId, "employeeId"),
    effectivePermissionCodes: parseCodes(
      v.effectivePermissionCodes,
      "effectivePermissionCodes",
    ),
    committees: parseList(
      v.committees,
      "committees",
      parseEmployeeCommitteeAccess,
    ),
  };
}

export function parseMyPermissions(payload: unknown): MyPermissions {
  const v = record(payload, "My permissions");
  return {
    employeeId: requireGuid(v.employeeId, "employeeId"),
    permissions: parseCodes(v.permissions, "permissions"),
    roleCodes: parseCodes(v.roleCodes, "roleCodes"),
    activeDepartmentId: requireNullableGuid(
      v.activeDepartmentId,
      "activeDepartmentId",
    ),
    roles: parseList(v.roles, "roles", (value) => {
      const role = record(value, "Active role");
      return {
        roleCode: requireString(role.roleCode, "roleCode"),
        scopeDepartmentId: requireNullableGuid(
          role.scopeDepartmentId,
          "scopeDepartmentId",
        ),
      };
    }),
    organizationalGroupCodes: parseCodes(
      v.organizationalGroupCodes,
      "organizationalGroupCodes",
    ),
  };
}
