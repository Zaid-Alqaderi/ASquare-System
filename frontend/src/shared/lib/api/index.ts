export { InternalApiError, InternalApiConfigurationError, InternalApiIntegrityError } from "./errors";
export { api } from "./api";
export { apiBrowser } from "./api.browser";
export { API_PATHS, ACTIVATION_RESEND_MS } from "./api.config";
export { INTERNAL_API_URL, getInternalApiBaseUrl } from "./client/api-client.helpers";
export type * from "./types";

import { api } from "./api";
import type {
  CreateEmployeeInput,
  CreateEmployeeResult,
  CurrentEmployee,
  EmployeeDirectoryItem,
} from "./types";

/** Convenience aliases kept for existing call sites. */
export async function listEmployees(
  signal?: AbortSignal,
): Promise<EmployeeDirectoryItem[]> {
  return api.employees.list(signal);
}

export async function createEmployee(
  input: CreateEmployeeInput,
  signal?: AbortSignal,
): Promise<CreateEmployeeResult> {
  return api.employees.create(input, signal);
}

export async function sendActivation(
  employeeId: string,
  signal?: AbortSignal,
): Promise<void> {
  return api.activation.send(employeeId, signal);
}

export async function getCurrentEmployee(
  signal?: AbortSignal,
): Promise<CurrentEmployee> {
  return api.session.me(signal);
}

export async function endBrowserSession(signal?: AbortSignal): Promise<void> {
  return api.session.logout(signal);
}
