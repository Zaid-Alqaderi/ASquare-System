import { ApiIntegrityError } from "../errors/api.errors";

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

export function requireString(value: unknown, field: string) {
  if (typeof value !== "string") {
    throw new ApiIntegrityError(`Missing string field '${field}'.`);
  }
  return value;
}

export function requireResult<T extends string>(
  value: unknown,
  allowed: readonly T[],
  field = "result",
): T {
  if (
    typeof value !== "string" ||
    !(allowed as readonly string[]).includes(value)
  ) {
    throw new ApiIntegrityError(`Invalid '${field}' value.`);
  }

  return value as T;
}
