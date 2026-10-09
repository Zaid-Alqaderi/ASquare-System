import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import {
  EXTERNAL_LINK_KINDS,
  FILE_SCAN_STATUSES,
  VISIBILITY_CHANNELS,
} from "../types/files.types";
import type {
  RepositoryExternalLink,
  RepositoryExternalLinkListResult,
  RepositoryFile,
  RepositoryFileListResult,
  RepositoryFileVersion,
} from "../types/files.types";
import { requireObject, requireOneOf } from "./parse.helpers";

export function parseRepositoryFileVersion(
  value: unknown,
): RepositoryFileVersion {
  const record = requireObject(value, "File version");
  return {
    id: requireGuid(record.id, "version.id"),
    versionNumber: requireNumber(record.versionNumber, "version.versionNumber"),
    originalFileName: requireString(
      record.originalFileName,
      "version.originalFileName",
    ),
    uploadedAt: requireString(record.uploadedAt, "version.uploadedAt"),
    uploadedByEmployeeId: requireGuid(
      record.uploadedByEmployeeId,
      "version.uploadedByEmployeeId",
    ),
    contentType: requireString(record.contentType, "version.contentType"),
    sizeBytes: requireNumber(record.sizeBytes, "version.sizeBytes"),
    scanStatus: requireOneOf(
      record.scanStatus,
      FILE_SCAN_STATUSES,
      "version.scanStatus",
    ),
  };
}

export function parseRepositoryFile(payload: unknown): RepositoryFile {
  const record = requireObject(payload, "File payload");
  return {
    id: requireGuid(record.id, "id"),
    displayName: requireString(record.displayName, "displayName"),
    description: requireNullableString(record.description, "description"),
    ownerEmployeeId: requireGuid(record.ownerEmployeeId, "ownerEmployeeId"),
    currentVersionId: requireGuid(record.currentVersionId, "currentVersionId"),
    createdAt: requireString(record.createdAt, "createdAt"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
    archivedAt: requireNullableString(record.archivedAt, "archivedAt"),
    archivedByEmployeeId: requireNullableGuid(
      record.archivedByEmployeeId,
      "archivedByEmployeeId",
    ),
    isArchived: requireBoolean(record.isArchived, "isArchived"),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    currentVersion: parseRepositoryFileVersion(record.currentVersion),
    projectId: requireNullableGuid(record.projectId, "projectId"),
    visibilityChannel: requireOneOf(
      record.visibilityChannel,
      VISIBILITY_CHANNELS,
      "visibilityChannel",
    ),
    visibilityDepartmentId: requireNullableGuid(
      record.visibilityDepartmentId,
      "visibilityDepartmentId",
    ),
  };
}

export function parseRepositoryFileListResult(
  payload: unknown,
): RepositoryFileListResult {
  const record = requireObject(payload, "File list payload");
  return {
    items: requireArray(record.items, "items").map(parseRepositoryFile),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}

export function parseRepositoryFileVersions(
  payload: unknown,
): RepositoryFileVersion[] {
  return requireArray(payload, "versions").map(parseRepositoryFileVersion);
}

export function parseRepositoryExternalLink(
  payload: unknown,
): RepositoryExternalLink {
  const record = requireObject(payload, "External link payload");
  return {
    id: requireGuid(record.id, "id"),
    displayName: requireString(record.displayName, "displayName"),
    url: requireString(record.url, "url"),
    description: requireNullableString(record.description, "description"),
    ownerEmployeeId: requireGuid(record.ownerEmployeeId, "ownerEmployeeId"),
    createdAt: requireString(record.createdAt, "createdAt"),
    updatedAt: requireString(record.updatedAt, "updatedAt"),
    archivedAt: requireNullableString(record.archivedAt, "archivedAt"),
    archivedByEmployeeId: requireNullableGuid(
      record.archivedByEmployeeId,
      "archivedByEmployeeId",
    ),
    isArchived: requireBoolean(record.isArchived, "isArchived"),
    rowVersion: requireGuid(record.rowVersion, "rowVersion"),
    kind: requireOneOf(record.kind, EXTERNAL_LINK_KINDS, "kind"),
    visibilityChannel: requireOneOf(
      record.visibilityChannel,
      VISIBILITY_CHANNELS,
      "visibilityChannel",
    ),
    visibilityDepartmentId: requireNullableGuid(
      record.visibilityDepartmentId,
      "visibilityDepartmentId",
    ),
  };
}

export function parseRepositoryExternalLinkListResult(
  payload: unknown,
): RepositoryExternalLinkListResult {
  const record = requireObject(payload, "External link list payload");
  return {
    items: requireArray(record.items, "items").map(parseRepositoryExternalLink),
    page: requireNumber(record.page, "page"),
    pageSize: requireNumber(record.pageSize, "pageSize"),
    totalCount: requireNumber(record.totalCount, "totalCount"),
  };
}
