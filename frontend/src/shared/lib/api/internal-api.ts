import { INTERNAL_API_URL } from "./internal-api.config";

export class InternalApiError extends Error {
  readonly status: number;
  readonly title: string | null;

  constructor(message: string, status: number, title: string | null = null) {
    super(message);
    this.name = "InternalApiError";
    this.status = status;
    this.title = title;
  }
}

export type EmployeeStatus =
  | "Pending"
  | "Active"
  | "Suspended"
  | "Locked"
  | "Disabled"
  | "Offboarded";

export interface EmployeeDirectoryItem {
  employeeId: string;
  email: string;
  firstName: string;
  lastName: string;
  status: EmployeeStatus;
  departmentId: string | null;
  lastActivationSentAt: string | null;
}

export interface CreateEmployeeInput {
  email: string;
  firstName: string;
  lastName: string;
  departmentId: string | null;
}

export interface CreateEmployeeResult {
  employeeId: string;
  email: string;
  status: EmployeeStatus;
}

export interface CurrentEmployee {
  employeeId: string;
  email: string;
  firstName: string;
  lastName: string;
  status: EmployeeStatus;
}

const STATUS_BY_NUMBER: EmployeeStatus[] = [
  "Pending",
  "Active",
  "Suspended",
  "Locked",
  "Disabled",
  "Offboarded",
];

export async function listEmployees(): Promise<EmployeeDirectoryItem[]> {
  const payload = await requestJson<unknown>("/api/v1/employees");
  if (!Array.isArray(payload)) {
    throw new InternalApiError("Employee list was not an array.", 500);
  }

  return payload.map(parseDirectoryItem);
}

export async function createEmployee(
  input: CreateEmployeeInput,
): Promise<CreateEmployeeResult> {
  return parseCreateResult(
    await requestJson<unknown>("/api/v1/employees", {
      method: "POST",
      body: JSON.stringify({
        email: input.email,
        firstName: input.firstName,
        lastName: input.lastName,
        departmentId: input.departmentId,
      }),
    }),
  );
}

export async function sendActivation(employeeId: string): Promise<void> {
  await requestJson<unknown>(`/api/v1/activation/${employeeId}`, {
    method: "POST",
  });
}

export async function getCurrentEmployee(): Promise<CurrentEmployee> {
  const payload = await requestJson<unknown>("/api/v1/me");
  const row = asRecord(payload);
  return {
    employeeId: requiredString(row.employeeId, "employeeId"),
    email: requiredString(row.email, "email"),
    firstName: requiredString(row.firstName, "firstName"),
    lastName: requiredString(row.lastName, "lastName"),
    status: parseStatus(row.status),
  };
}

export async function endBrowserSession(): Promise<void> {
  await requestJson<unknown>("/api/v1/session/logout", {
    method: "POST",
  });
}

async function requestJson<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`${INTERNAL_API_URL}${path}`, {
      ...init,
      credentials: "include",
      headers: {
        Accept: "application/json",
        ...(init?.body ? { "Content-Type": "application/json" } : {}),
        ...init?.headers,
      },
    });
  } catch {
    throw new InternalApiError(
      "Could not reach the internal API. Confirm the Host is running.",
      0,
    );
  }

  if (!response.ok) {
    throw await readApiError(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

async function readApiError(response: Response): Promise<InternalApiError> {
  try {
    const payload = (await response.json()) as {
      detail?: unknown;
      title?: unknown;
    };
    const detail =
      typeof payload.detail === "string" && payload.detail.trim()
        ? payload.detail
        : "The request failed.";
    const title = typeof payload.title === "string" ? payload.title : null;
    return new InternalApiError(detail, response.status, title);
  } catch {
    return new InternalApiError("The request failed.", response.status);
  }
}

function parseDirectoryItem(value: unknown): EmployeeDirectoryItem {
  const row = asRecord(value);
  return {
    employeeId: requiredString(row.employeeId, "employeeId"),
    email: requiredString(row.email, "email"),
    firstName: requiredString(row.firstName, "firstName"),
    lastName: requiredString(row.lastName, "lastName"),
    status: parseStatus(row.status),
    departmentId: optionalId(row.departmentId),
    lastActivationSentAt: optionalInstant(row.lastActivationSentAt),
  };
}

function parseCreateResult(value: unknown): CreateEmployeeResult {
  const row = asRecord(value);
  return {
    employeeId: requiredString(row.employeeId, "employeeId"),
    email: requiredString(row.email, "email"),
    status: parseStatus(row.status),
  };
}

function parseStatus(value: unknown): EmployeeStatus {
  if (typeof value === "string" && STATUS_BY_NUMBER.includes(value as EmployeeStatus)) {
    return value as EmployeeStatus;
  }

  if (typeof value === "number" && STATUS_BY_NUMBER[value]) {
    return STATUS_BY_NUMBER[value];
  }

  throw new InternalApiError("Employee status was not recognized.", 500);
}

function asRecord(value: unknown): Record<string, unknown> {
  if (value && typeof value === "object" && !Array.isArray(value)) {
    return value as Record<string, unknown>;
  }

  throw new InternalApiError("The API returned an unexpected payload.", 500);
}

function requiredString(value: unknown, field: string): string {
  if (typeof value === "string" && value.trim()) {
    return value;
  }

  throw new InternalApiError(`Missing ${field} in the API response.`, 500);
}

function optionalId(value: unknown): string | null {
  if (value == null || value === "") {
    return null;
  }

  if (typeof value === "string") {
    return value;
  }

  throw new InternalApiError("Department id was not recognized.", 500);
}

function optionalInstant(value: unknown): string | null {
  if (value == null || value === "") {
    return null;
  }

  if (typeof value === "string") {
    return value;
  }

  throw new InternalApiError("Activation timestamp was not recognized.", 500);
}
