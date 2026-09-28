import { InternalApiIntegrityError } from "../lib/api/errors/api.errors";
import type { EmploymentStatus } from "../lib/api/types/employment.types";
import type { CurrentEmployee } from "../lib/api/types/session.types";

/**
 * What the app knows about the visitor after asking `/me`. The three cases are deliberately separate:
 *  - `active`: a valid session for an Active employee; the app may render.
 *  - `inactive`: a valid, correctly parsed `/me` response, but the account is not Active (PendingOnboarding or
 *    Deactivated). We know who they are and that they may not use the app.
 *  - `unknown`: `/me` failed, so we could not verify the session. `sessionMayExist` says whether a live session cookie
 *    could still be sitting in the browser: true only when the Host answered `/me` with a 2xx we could not use
 *    (contract violation). A network failure, 401 or 5xx means the Host itself does not see a valid session.
 */
export type SessionCheck =
  | { kind: "active"; employee: CurrentEmployee }
  | { kind: "inactive"; status: EmploymentStatus }
  | { kind: "unknown"; sessionMayExist: boolean };

export async function checkSession(
  fetchMe: () => Promise<CurrentEmployee>,
): Promise<SessionCheck> {
  let employee: CurrentEmployee;
  try {
    employee = await fetchMe();
  } catch (cause) {
    return {
      kind: "unknown",
      sessionMayExist: cause instanceof InternalApiIntegrityError,
    };
  }

  // Only reached with a valid, parsed response, so a non-Active status is a fact about the account, not a failure.
  return employee.status === "Active"
    ? { kind: "active", employee }
    : { kind: "inactive", status: employee.status };
}

export const LOGOUT_TIMEOUT_MS = 5000;

export interface LeaveAppDeps {
  logout: (signal?: AbortSignal) => Promise<void>;
  redirectToLogin: () => void;
  logoutTimeoutMs?: number;
}

/**
 * Sends a visitor who may not use the app to the login page, ending their session first when one may exist.
 *
 * The login page treats a visitor as already signed in when the `identity_access` cookie is present and `/me` answers
 * 200 (worker `hasValidIdentityAccess`), and then forwards them back into the app. `/me` answers 200 for a Deactivated
 * or PendingOnboarding employee, so redirecting without ending the session would loop. Logout clears the cookie
 * (the Host deletes it whatever the outcome), after which the login page shows its form.
 *
 * Logout is best effort: if it fails or hangs the visitor is still redirected, so they are never stuck on a broken
 * state; the worst case is the loop that existed before. It is skipped when no session can exist ("unknown" with
 * `sessionMayExist` false): there the Host already rejects the cookie, so the login page will not bounce them back.
 */
export async function leaveApp(
  session: Exclude<SessionCheck, { kind: "active" }>,
  {
    logout,
    redirectToLogin,
    logoutTimeoutMs = LOGOUT_TIMEOUT_MS,
  }: LeaveAppDeps,
): Promise<void> {
  const sessionMayExist =
    session.kind === "inactive" || session.sessionMayExist;

  if (sessionMayExist) {
    const controller = new AbortController();
    let timer: ReturnType<typeof setTimeout> | undefined;
    const timedOut = new Promise<void>((resolve) => {
      timer = setTimeout(() => {
        controller.abort();
        resolve();
      }, logoutTimeoutMs);
    });

    try {
      await Promise.race([logout(controller.signal), timedOut]);
    } catch {
      // Redirect anyway: the goal is to get off this session, and a failed call must not trap the visitor.
    } finally {
      clearTimeout(timer);
    }
  }

  redirectToLogin();
}
