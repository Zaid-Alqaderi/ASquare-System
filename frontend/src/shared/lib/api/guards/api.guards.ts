import { InternalApiIntegrityError } from "../errors/api.errors";

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

export function requireString(value: unknown, field: string) {
  if (typeof value !== "string" || !value.trim()) {
    throw new InternalApiIntegrityError(`Missing string field '${field}'.`);
  }
  return value;
}

export function requireNullableString(value: unknown, field: string) {
  if (value === null || value === undefined || value === "") {
    return null;
  }
  if (typeof value === "string") {
    return value;
  }
  throw new InternalApiIntegrityError(
    `Invalid nullable string field '${field}'.`,
  );
}

export function requireNumber(value: unknown, field: string) {
  if (typeof value !== "number" || !Number.isFinite(value)) {
    throw new InternalApiIntegrityError(`Missing number field '${field}'.`);
  }
  return value;
}

export function requireNullableNumber(value: unknown, field: string) {
  if (value === null || value === undefined) {
    return null;
  }
  if (typeof value === "number" && Number.isFinite(value)) {
    return value;
  }
  throw new InternalApiIntegrityError(`Invalid nullable number field '${field}'.`);
}

export function requireBoolean(value: unknown, field: string) {
  if (typeof value !== "boolean") {
    throw new InternalApiIntegrityError(`Missing boolean field '${field}'.`);
  }
  return value;
}

export function requireArray(value: unknown, field: string) {
  if (!Array.isArray(value)) {
    throw new InternalApiIntegrityError(`Missing array field '${field}'.`);
  }
  return value;
}

export function requireGuid(value: unknown, field: string) {
  return requireString(value, field);
}

export function requireNullableGuid(value: unknown, field: string) {
  return requireNullableString(value, field);
}
