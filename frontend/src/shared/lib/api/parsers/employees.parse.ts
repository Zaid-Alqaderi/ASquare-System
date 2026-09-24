import { InternalApiIntegrityError } from "../errors/api.errors";
import {
  isRecord,
  requireArray,
  requireNullableGuid,
  requireNullableString,
  requireString,
} from "../guards";
import type {
  CreateEmployeeResult,
  EmployeeDirectoryItem,
  EmployeeStatus,
} from "../types/employees.types";

const STATUS_BY_NUMBER: EmployeeStatus[] = [
  "Pending",
  "Active",
  "Suspended",
  "Locked",
  "Disabled",
  "Offboarded",
];

export function parseEmployeeStatus(value: unknown): EmployeeStatus {
  if (
    typeof value === "string" &&
    STATUS_BY_NUMBER.includes(value as EmployeeStatus)
  ) {
    return value as EmployeeStatus;
  }

  if (typeof value === "number" && STATUS_BY_NUMBER[value]) {
    return STATUS_BY_NUMBER[value];
  }

  throw new InternalApiIntegrityError("Employee status was not recognized.");
}

export function parseEmployeeDirectoryItem(
  value: unknown,
): EmployeeDirectoryItem {
  if (!isRecord(value)) {
    throw new InternalApiIntegrityError(
      "Employee directory item was not an object.",
    );
  }

  return {
    employeeId: requireString(value.employeeId, "employeeId"),
    email: requireString(value.email, "email"),
    firstName: requireString(value.firstName, "firstName"),
    lastName: requireString(value.lastName, "lastName"),
    status: parseEmployeeStatus(value.status),
    departmentId: requireNullableGuid(value.departmentId, "departmentId"),
    lastActivationSentAt: requireNullableString(
      value.lastActivationSentAt,
      "lastActivationSentAt",
    ),
  };
}

export function parseEmployeeDirectoryList(
  payload: unknown,
): EmployeeDirectoryItem[] {
  return requireArray(payload, "employees").map(parseEmployeeDirectoryItem);
}

export function parseCreateEmployeeResult(
  payload: unknown,
): CreateEmployeeResult {
  if (!isRecord(payload)) {
    throw new InternalApiIntegrityError(
      "Create employee result was not an object.",
    );
  }

  return {
    employeeId: requireString(payload.employeeId, "employeeId"),
    email: requireString(payload.email, "email"),
    status: parseEmployeeStatus(payload.status),
  };
}
