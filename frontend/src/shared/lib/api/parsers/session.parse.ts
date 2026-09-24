import { InternalApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireString } from "../guards";
import { parseEmployeeStatus } from "./employees.parse";
import type { CurrentEmployee } from "../types/session.types";

export function parseCurrentEmployee(payload: unknown): CurrentEmployee {
  if (!isRecord(payload)) {
    throw new InternalApiIntegrityError(
      "Current employee payload was not an object.",
    );
  }

  return {
    employeeId: requireString(payload.employeeId, "employeeId"),
    email: requireString(payload.email, "email"),
    firstName: requireString(payload.firstName, "firstName"),
    lastName: requireString(payload.lastName, "lastName"),
    status: parseEmployeeStatus(payload.status),
  };
}
