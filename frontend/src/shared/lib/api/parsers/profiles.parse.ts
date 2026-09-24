import { InternalApiIntegrityError } from "../errors/api.errors";
import {
  isRecord,
  requireArray,
  requireGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import type {
  ProfileDepartment,
  ProfileDetail,
  ProfileListItem,
  ProfileListResult,
} from "../types/profiles.types";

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
    throw new InternalApiIntegrityError(
      "Profile list item was not an object.",
    );
  }

  return {
    employeeId: requireGuid(value.employeeId, "employeeId"),
    displayName: requireString(value.displayName, "displayName"),
    workEmail: requireString(value.workEmail, "workEmail"),
    department: parseDepartment(value.department),
    jobTitle: requireNullableString(value.jobTitle, "jobTitle"),
    professionalBiography: requireNullableString(
      value.professionalBiography,
      "professionalBiography",
    ),
    workPhone: requireNullableString(value.workPhone, "workPhone"),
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
    displayName: requireString(payload.displayName, "displayName"),
    workEmail: requireString(payload.workEmail, "workEmail"),
    department: parseDepartment(payload.department),
    jobTitle: requireNullableString(payload.jobTitle, "jobTitle"),
    professionalBiography: requireNullableString(
      payload.professionalBiography,
      "professionalBiography",
    ),
    workPhone: requireNullableString(payload.workPhone, "workPhone"),
    rowVersion: requireString(
      typeof payload.rowVersion === "string"
        ? payload.rowVersion
        : payload.rowVersion != null
          ? String(payload.rowVersion)
          : payload.rowVersion,
      "rowVersion",
    ),
  };
}
