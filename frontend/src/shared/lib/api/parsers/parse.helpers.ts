import { InternalApiIntegrityError } from "../errors/api.errors";
import { isRecord } from "../guards";

/** String that must be one of the backend's documented vocabulary values. */
export function requireOneOf<T extends string>(
  value: unknown,
  allowed: readonly T[],
  field: string,
): T {
  if (
    typeof value === "string" &&
    (allowed as readonly string[]).includes(value)
  ) {
    return value as T;
  }
  throw new InternalApiIntegrityError(
    `Field '${field}' was not one of: ${allowed.join(", ")}.`,
  );
}

export function requireObject(
  value: unknown,
  what: string,
): Record<string, unknown> {
  if (!isRecord(value)) {
    throw new InternalApiIntegrityError(`${what} was not an object.`);
  }
  return value;
}

/** Parses `value` with `parse` unless it is null/undefined. */
export function parseNullable<T>(
  value: unknown,
  parse: (value: unknown) => T,
): T | null {
  return value === null || value === undefined ? null : parse(value);
}
