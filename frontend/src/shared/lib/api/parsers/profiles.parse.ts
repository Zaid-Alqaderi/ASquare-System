import { InternalApiIntegrityError } from "../errors/api.errors";
import {
  isRecord,
  requireArray,
  requireGuid,
  requireNullableGuid,
  requireNullableNumber,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import type {
  ProfileActivityItem,
  ProfileActivityResult,
  ProfileDepartment,
  ProfileDetail,
  ProfileGender,
  ProfileListItem,
  ProfileListResult,
  PublicProfile,
} from "../types/profiles.types";

function parseGender(value: unknown): ProfileGender | null {
  if (value === null || value === undefined) {
    return null;
  }

  if (value === "Female" || value === "Male") {
    return value;
  }

  throw new InternalApiIntegrityError("Profile gender was not recognized.");
}

function parseDepartment(value: unknown): ProfileDepartment | null {
  if (value === null || value === undefined) {
    return null;
  }

  if (!isRecord(value)) {
    throw new InternalApiIntegrityError(
      "Profile department was not an object.",
    );
  }

  return {
    id: requireGuid(value.id, "department.id"),
    code: requireString(value.code, "department.code"),
    displayName: requireString(value.displayName, "department.displayName"),
  };
}

export function parseProfileListItem(value: unknown): ProfileListItem {
  if (!isRecord(value)) {
    throw new InternalApiIntegrityError("Profile list item was not an object.");
  }

  return {
    employeeId: requireGuid(value.employeeId, "employeeId"),
    username: requireString(value.username, "username"),
    displayName: requireString(value.displayName, "displayName"),
    workEmail: requireNullableString(value.workEmail, "workEmail"),
    department: parseDepartment(value.department),
    jobTitle: requireNullableString(value.jobTitle, "jobTitle"),
    professionalBiography: requireNullableString(
      value.professionalBiography,
      "professionalBiography",
    ),
    workPhone: requireNullableString(value.workPhone, "workPhone"),
    gender: parseGender(value.gender),
  };
}

export function parseProfileListResult(payload: unknown): ProfileListResult {
  if (!isRecord(payload)) {
    throw new InternalApiIntegrityError(
      "Profile list payload was not an object.",
    );
  }

  return {
    page: requireNumber(payload.page, "page"),
    pageSize: requireNumber(payload.pageSize, "pageSize"),
    totalCount: requireNumber(payload.totalCount, "totalCount"),
    items: requireArray(payload.items, "items").map(parseProfileListItem),
  };
}

export function parseProfileDetail(payload: unknown): ProfileDetail {
  if (!isRecord(payload)) {
    throw new InternalApiIntegrityError(
      "Profile detail payload was not an object.",
    );
  }

  return {
    employeeId: requireGuid(payload.employeeId, "employeeId"),
    username: requireString(payload.username, "username"),
    displayName: requireString(payload.displayName, "displayName"),
    workEmail: requireNullableString(payload.workEmail, "workEmail"),
    department: parseDepartment(payload.department),
    jobTitle: requireNullableString(payload.jobTitle, "jobTitle"),
    professionalBiography: requireNullableString(
      payload.professionalBiography,
      "professionalBiography",
    ),
    workPhone: requireNullableString(payload.workPhone, "workPhone"),
    rowVersion: requireGuid(payload.rowVersion, "rowVersion"),
    gender: parseGender(payload.gender),
  };
}

export function parsePublicProfile(payload: unknown): PublicProfile {
  if (!isRecord(payload)) {
    throw new InternalApiIntegrityError(
      "Public profile payload was not an object.",
    );
  }

  return {
    employeeId: requireGuid(payload.employeeId, "employeeId"),
    username: requireString(payload.username, "username"),
    displayName: requireString(payload.displayName, "displayName"),
    department: parseDepartment(payload.department),
    jobTitle: requireNullableString(payload.jobTitle, "jobTitle"),
    professionalBiography: requireNullableString(
      payload.professionalBiography,
      "professionalBiography",
    ),
    gender: parseGender(payload.gender),
    hireYear: requireNullableNumber(payload.hireYear, "hireYear"),
  };
}

function parseActivityItem(value: unknown): ProfileActivityItem {
  if (!isRecord(value)) {
    throw new InternalApiIntegrityError(
      "Profile activity item was not an object.",
    );
  }

  return {
    id: requireGuid(value.id, "id"),
    occurredAt: requireString(value.occurredAt, "occurredAt"),
    moduleCode: requireString(value.moduleCode, "moduleCode"),
    actionCode: requireString(value.actionCode, "actionCode"),
    resourceType: requireString(value.resourceType, "resourceType"),
    resourceId: requireNullableGuid(value.resourceId, "resourceId"),
  };
}

export function parseProfileActivityResult(
  payload: unknown,
): ProfileActivityResult {
  if (!isRecord(payload)) {
    throw new InternalApiIntegrityError(
      "Profile activity payload was not an object.",
    );
  }

  return {
    page: requireNumber(payload.page, "page"),
    pageSize: requireNumber(payload.pageSize, "pageSize"),
    totalCount: requireNumber(payload.totalCount, "totalCount"),
    items: requireArray(payload.items, "items").map(parseActivityItem),
  };
}
