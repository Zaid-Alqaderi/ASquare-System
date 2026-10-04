import { InternalApiError } from "./api.errors";

const hasStatus = (error: unknown, status: number) =>
  error instanceof InternalApiError && error.status === status;

/** Any 409. Some are business-rule conflicts (with their own `detail`), not stale versions. */
export const isConflictError = (error: unknown) => hasStatus(error, 409);
/**
 * 409 caused by a stale rowVersion: every module answers these with "The <thing> was modified by another request."
 * (Calendar, MeetingDetails, Tasks, Files). Callers should reload the resource to pick up the new rowVersion.
 */
export const isStaleVersionError = (error: unknown) =>
  hasStatus(error, 409) &&
  /modified by another request/i.test((error as InternalApiError).message);
export const isForbiddenError = (error: unknown) => hasStatus(error, 403);
export const isNotFoundError = (error: unknown) => hasStatus(error, 404);
/** 413: upload exceeds the size limit. */
export const isPayloadTooLargeError = (error: unknown) => hasStatus(error, 413);
/** 422: the request was well formed but the resource state or content is not acceptable. */
export const isUnprocessableError = (error: unknown) => hasStatus(error, 422);
/** 503: a dependency (the malware scanner) is unavailable. */
export const isServiceUnavailableError = (error: unknown) =>
  hasStatus(error, 503);

export const CONFLICT_MESSAGE =
  "Someone else changed this while you were editing. The latest version has been loaded; review it and try again.";

/**
 * Message for an API failure. The status-specific text wins over the server detail only where the server sends no
 * body (413 and 503 from the host or proxy carry none), otherwise the backend's `detail` is shown as is.
 */
export function describeApiError(
  error: unknown,
  fallback = "The request failed.",
): string {
  if (!(error instanceof InternalApiError)) {
    return fallback;
  }

  switch (error.status) {
    case 403:
      return "You do not have permission to do that.";
    case 404:
      return "This item no longer exists or is not visible to you.";
    case 409:
      return isStaleVersionError(error) ? CONFLICT_MESSAGE : error.message;
    case 413:
      return "That file is too large. The limit is 100 MB.";
    case 503:
      return "A required service (the file scanner) is temporarily unavailable. Nothing was saved; try again in a few minutes.";
    default:
      return error.message || fallback;
  }
}
