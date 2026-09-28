import {
  requireArray,
  requireBoolean,
  requireGuid,
  requireNullableGuid,
  requireNullableString,
  requireNumber,
  requireString,
} from "../guards";
import { SECRET_CATEGORIES, SECRET_STATUSES } from "../types/secrets.types";
import type {
  SecretAuditEntry,
  SecretCredentialDetail,
  SecretCredentialReveal,
  SecretCredentialSummary,
  SecretCredentialVersion,
} from "../types/secrets.types";
import { requireObject, requireOneOf } from "./parse.helpers";

export function parseSecretCredentialSummary(
  value: unknown,
): SecretCredentialSummary {
  const record = requireObject(value, "Secret credential");
  return {
    id: requireGuid(record.id, "id"),
    clientId: requireString(record.clientId, "clientId"),
    name: requireString(record.name, "name"),
    description: requireNullableString(record.description, "description"),
    consumer: requireNullableString(record.consumer, "consumer"),
    category: requireOneOf(record.category, SECRET_CATEGORIES, "category"),
    status: requireOneOf(record.status, SECRET_STATUSES, "status"),
    createdAt: requireString(record.createdAt, "createdAt"),
    createdByEmployeeId: requireNullableGuid(
      record.createdByEmployeeId,
      "createdByEmployeeId",
    ),
    lastRotatedAt: requireNullableString(record.lastRotatedAt, "lastRotatedAt"),
    lastRotatedByEmployeeId: requireNullableGuid(
      record.lastRotatedByEmployeeId,
      "lastRotatedByEmployeeId",
    ),
    expiresAt: requireNullableString(record.expiresAt, "expiresAt"),
    activeSecretPrefix: requireNullableString(
      record.activeSecretPrefix,
      "activeSecretPrefix",
    ),
  };
}

export function parseSecretCredentialSummaries(
  value: unknown,
): SecretCredentialSummary[] {
  return requireArray(value, "Secret credentials").map(
    parseSecretCredentialSummary,
  );
}

function parseSecretCredentialVersion(value: unknown): SecretCredentialVersion {
  const record = requireObject(value, "Credential version");
  return {
    id: requireGuid(record.id, "id"),
    versionNumber: requireNumber(record.versionNumber, "versionNumber"),
    secretPrefix: requireString(record.secretPrefix, "secretPrefix"),
    createdAt: requireString(record.createdAt, "createdAt"),
    revokedAt: requireNullableString(record.revokedAt, "revokedAt"),
    status: requireOneOf(record.status, SECRET_STATUSES, "status"),
  };
}

export function parseSecretCredentialDetail(
  value: unknown,
): SecretCredentialDetail {
  const record = requireObject(value, "Secret credential");
  return {
    id: requireGuid(record.id, "id"),
    clientId: requireString(record.clientId, "clientId"),
    name: requireString(record.name, "name"),
    description: requireNullableString(record.description, "description"),
    consumer: requireNullableString(record.consumer, "consumer"),
    notes: requireNullableString(record.notes, "notes"),
    category: requireOneOf(record.category, SECRET_CATEGORIES, "category"),
    status: requireOneOf(record.status, SECRET_STATUSES, "status"),
    createdAt: requireString(record.createdAt, "createdAt"),
    createdByEmployeeId: requireNullableGuid(
      record.createdByEmployeeId,
      "createdByEmployeeId",
    ),
    lastRotatedAt: requireNullableString(record.lastRotatedAt, "lastRotatedAt"),
    lastRotatedByEmployeeId: requireNullableGuid(
      record.lastRotatedByEmployeeId,
      "lastRotatedByEmployeeId",
    ),
    expiresAt: requireNullableString(record.expiresAt, "expiresAt"),
    versions: requireArray(record.versions, "versions").map(
      parseSecretCredentialVersion,
    ),
  };
}

export function parseSecretCredentialReveal(
  value: unknown,
): SecretCredentialReveal {
  const record = requireObject(value, "Secret credential reveal");
  return {
    machineClientId: requireGuid(record.machineClientId, "machineClientId"),
    clientId: requireString(record.clientId, "clientId"),
    credentialId: requireGuid(record.credentialId, "credentialId"),
    secret: requireString(record.secret, "secret"),
  };
}

function parseSecretAuditEntry(value: unknown): SecretAuditEntry {
  const record = requireObject(value, "Audit entry");
  return {
    id: requireGuid(record.id, "id"),
    occurredAt: requireString(record.occurredAt, "occurredAt"),
    actionCode: requireString(record.actionCode, "actionCode"),
    actorKind: requireString(record.actorKind, "actorKind"),
    actorEmployeeId: requireNullableGuid(
      record.actorEmployeeId,
      "actorEmployeeId",
    ),
    actorSubjectId: requireNullableGuid(
      record.actorSubjectId,
      "actorSubjectId",
    ),
    denied: requireBoolean(record.denied, "denied"),
  };
}

export function parseSecretAuditEntries(value: unknown): SecretAuditEntry[] {
  return requireArray(value, "Audit history").map(parseSecretAuditEntry);
}
