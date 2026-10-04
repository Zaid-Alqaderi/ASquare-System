import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { InternalApiError } from "../lib/api/errors/api.errors";
import { parseCurrentEmployee } from "../lib/api/parsers/session.parse";
import { checkSession, leaveApp, type SessionCheck } from "./sessionCheck";

// Payloads have the shape GET /api/v1/me really returns (status is the backend's EmploymentStatus string).
const me = (status: string, lastName = "Lovelace") => ({
  employeeId: "40000000-0000-0000-0000-0000000000a1",
  email: "ada@a-square.org",
  firstName: "Ada",
  lastName,
  status,
});

const fetchMeWith = (payload: unknown) => () =>
  Promise.resolve(parseCurrentEmployee(payload));

describe("checkSession (what AuthGate acts on)", () => {
  it("Active: renders the app", async () => {
    const result = await checkSession(fetchMeWith(me("Active")));
    assert.equal(result.kind, "active");
    if (result.kind === "active") {
      assert.equal(result.employee.email, "ada@a-square.org");
    }
  });

  it("Active with a single-word name (lastName is empty): still renders", async () => {
    assert.equal(
      (await checkSession(fetchMeWith(me("Active", "")))).kind,
      "active",
    );
  });

  for (const status of ["PendingOnboarding", "Deactivated"] as const) {
    it(`${status}: valid session, inactive account => redirect, no app`, async () => {
      assert.deepEqual(await checkSession(fetchMeWith(me(status))), {
        kind: "inactive",
        status,
      });
    });
  }

  it("a 401 from /me is unknown, not inactive", async () => {
    const result = await checkSession(() =>
      Promise.reject(new InternalApiError("no session", 401)),
    );
    assert.deepEqual(result, { kind: "unknown", sessionMayExist: false });
  });

  it("a network failure is unknown, not inactive", async () => {
    const result = await checkSession(() =>
      Promise.reject(new InternalApiError("unreachable", 0)),
    );
    assert.deepEqual(result, { kind: "unknown", sessionMayExist: false });
  });

  it("an unparsable 200 is unknown, but a session may exist (the Host accepted the cookie)", async () => {
    assert.deepEqual(await checkSession(fetchMeWith(me("Suspended"))), {
      kind: "unknown",
      sessionMayExist: true,
    });
  });
});

const inactive: SessionCheck = { kind: "inactive", status: "Deactivated" };
const unverified: SessionCheck = { kind: "unknown", sessionMayExist: false };
const unusableResponse: SessionCheck = {
  kind: "unknown",
  sessionMayExist: true,
};
const never = () => new Promise<void>(() => {});

function harness(logout: (signal?: AbortSignal) => Promise<void>) {
  const calls: string[] = [];
  return {
    calls,
    deps: {
      logout: (signal?: AbortSignal) => {
        calls.push("logout:start");
        return logout(signal).then(
          () => void calls.push("logout:done"),
          (error) => {
            calls.push("logout:failed");
            throw error;
          },
        );
      },
      redirectToLogin: () => void calls.push("redirect"),
      logoutTimeoutMs: 20,
    },
  };
}

describe("leaveApp (logout before redirect)", () => {
  it("inactive: logout completes before the redirect, and redirect happens once", async () => {
    const { calls, deps } = harness(
      () => new Promise((resolve) => setTimeout(resolve, 5)),
    );
    await leaveApp(inactive, deps);
    assert.deepEqual(calls, ["logout:start", "logout:done", "redirect"]);
  });

  it("inactive: still redirects when the logout call fails", async () => {
    const { calls, deps } = harness(() =>
      Promise.reject(new InternalApiError("unreachable", 0)),
    );
    await leaveApp(inactive, deps);
    assert.deepEqual(calls, ["logout:start", "logout:failed", "redirect"]);
  });

  it("inactive: still redirects when logout answers with an error status", async () => {
    const { calls, deps } = harness(() =>
      Promise.reject(new InternalApiError("server error", 500)),
    );
    await leaveApp(inactive, deps);
    assert.equal(calls.at(-1), "redirect");
  });

  it("inactive: still redirects when logout never answers (bounded wait, request aborted)", async () => {
    let aborted = false;
    const { calls, deps } = harness((signal) => {
      signal?.addEventListener("abort", () => (aborted = true));
      return never();
    });
    await leaveApp(inactive, deps);
    assert.deepEqual(calls, ["logout:start", "redirect"]);
    assert.equal(aborted, true);
  });

  it("unknown with no possible session: redirects without calling logout", async () => {
    const { calls, deps } = harness(() => Promise.resolve());
    await leaveApp(unverified, deps);
    assert.deepEqual(calls, ["redirect"]);
  });

  it("unknown but the Host answered 200 with an unusable body: logs out, then redirects", async () => {
    const { calls, deps } = harness(() => Promise.resolve());
    await leaveApp(unusableResponse, deps);
    assert.deepEqual(calls, ["logout:start", "logout:done", "redirect"]);
  });

  it("end to end: PendingOnboarding /me -> logout -> redirect", async () => {
    const session = await checkSession(fetchMeWith(me("PendingOnboarding")));
    assert.equal(session.kind, "inactive");
    const { calls, deps } = harness(() => Promise.resolve());
    await leaveApp(session as Exclude<SessionCheck, { kind: "active" }>, deps);
    assert.deepEqual(calls, ["logout:start", "logout:done", "redirect"]);
  });
});
