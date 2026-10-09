export {
  InternalApiError,
  InternalApiConfigurationError,
  InternalApiIntegrityError,
} from "./errors";
export {
  CONFLICT_MESSAGE,
  describeApiError,
  isConflictError,
  isForbiddenError,
  isNotFoundError,
  isPayloadTooLargeError,
  isServiceUnavailableError,
  isStaleVersionError,
  isUnprocessableError,
} from "./errors";
export { api } from "./api";
export { apiBrowser } from "./api.browser";
export { collectPages, type CollectedList } from "./pagination";
export {
  committeesApi,
  employmentApi,
  newEmploymentMutationIds,
  organizationApi,
} from "./employment.client";
export { API_PATHS } from "./api.config";
export {
  INTERNAL_API_URL,
  getInternalApiBaseUrl,
} from "./client/api-client.helpers";
export {
  CAREER_ENGAGEMENT_TYPES,
  CAREER_APPLICATION_STATUSES,
  EMPLOYMENT_STATUSES,
  GENDERS,
  LEAVE_APPROVAL_DECISIONS,
  LEAVE_APPROVAL_STAGES,
  LEAVE_STATUSES,
  LEAVE_TYPES,
  ROLE_CODES,
  SERVICE_REQUEST_STATUSES,
  VENDOR_STATUSES,
} from "./types";
export type * from "./types";

import { api } from "./api";
import type { CurrentEmployee } from "./types";

/** Convenience aliases kept for existing call sites. */
export async function getCurrentEmployee(
  signal?: AbortSignal,
): Promise<CurrentEmployee> {
  return api.session.me(signal);
}

export async function endBrowserSession(signal?: AbortSignal): Promise<void> {
  return api.session.logout(signal);
}
