import { InternalApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireString } from "../guards";
import { parseEmploymentStatus } from "./employment.parse";
import type { CurrentEmployee } from "../types/session.types";

export function parseCurrentEmployee(payload: unknown): CurrentEmployee {
  if (!isRecord(payload)) {
    throw new InternalApiIntegrityError(
      "Current employee payload was not an object.",
    );
  }

  // The backend derives first/last name by splitting the one stored displayName, so a
  // single-word name legitimately arrives with lastName === "".
  if (typeof payload.lastName !== "string") {
    throw new InternalApiIntegrityError("Missing string field 'lastName'.");
  }

  return {
    employeeId: requireString(payload.employeeId, "employeeId"),
    email: requireString(payload.email, "email"),
    firstName: requireString(payload.firstName, "firstName"),
    lastName: payload.lastName,
    status: parseEmploymentStatus(payload.status),
  };
}
