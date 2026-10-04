import { ApiIntegrityError } from "../errors/api.errors";

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

export function requireString(value: unknown, field: string) {
  if (typeof value !== "string" || value.length === 0) {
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

export function requireStringArray(
  value: unknown,
  field: string,
  length: number,
) {
  if (!Array.isArray(value) || value.length !== length) {
    throw new ApiIntegrityError(`Invalid array field '${field}'.`);
  }

  return value.map((item, index) => {
    if (typeof item !== "string" || item.length === 0) {
      throw new ApiIntegrityError(`Missing string field '${field}[${index}]'.`);
    }

    return item;
  });
}
