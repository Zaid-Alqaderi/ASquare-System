import type { EmploymentStatus } from "../lib/api/types/employment.types";
import type { CurrentEmployee } from "../lib/api/types/session.types";

/**
 * What the app knows about the visitor after asking `/me`. The three cases are deliberately separate:
 *  - `active`: a valid session for an Active employee; the app may render.
 *  - `inactive`: a valid, correctly parsed `/me` response, but the account is not Active (PendingOnboarding or
 *    Deactivated). We know who they are and that they may not use the app.
 *  - `unknown`: `/me` failed (network, 401 after refresh, unparsable body). We do not know anything about the session.
 */
export type SessionCheck =
  | { kind: "active"; employee: CurrentEmployee }
  | { kind: "inactive"; status: EmploymentStatus }
  | { kind: "unknown" };

export async function checkSession(
  fetchMe: () => Promise<CurrentEmployee>,
): Promise<SessionCheck> {
  let employee: CurrentEmployee;
  try {
    employee = await fetchMe();
  } catch {
    return { kind: "unknown" };
  }

  // Only reached with a valid, parsed response, so a non-Active status is a fact about the account, not a failure.
  return employee.status === "Active"
    ? { kind: "active", employee }
    : { kind: "inactive", status: employee.status };
}
