import { InternalApiError } from "@/shared/lib/api";

export function isConflict(cause: unknown): cause is InternalApiError {
  return cause instanceof InternalApiError && cause.status === 409;
}

/** Backend `{ detail }` text when there is one, with a plain reason for the statuses the portal can return. */
export function describeError(cause: unknown, fallback: string): string {
  if (!(cause instanceof InternalApiError)) {
    return fallback;
  }

  if (cause.status === 403) {
    return "You don't have access to this. Viewing the portal requires the Employees.View permission, and only the CEO can make changes.";
  }

  if (cause.status === 401) {
    return "Your session is no longer valid for this action. Sign in again.";
  }

  return cause.message || fallback;
}

/**
 * The backend replays a request whose correlation/operation ids it has already seen, so the ids must survive a retry
 * of the *same* request (network drop, 5xx) and change once the outcome is decided (success or a 4xx).
 */
export function shouldRotateIds(cause: unknown): boolean {
  return (
    cause instanceof InternalApiError &&
    cause.status >= 400 &&
    cause.status < 500
  );
}
