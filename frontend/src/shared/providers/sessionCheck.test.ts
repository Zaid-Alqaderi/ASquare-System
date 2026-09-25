import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { InternalApiError } from "../lib/api/errors/api.errors";
import { parseCurrentEmployee } from "../lib/api/parsers/session.parse";
import { checkSession } from "./sessionCheck";

// Payloads have the shape GET /api/v1/me really returns (status is the backend's EmploymentStatus string).
const me = (status: string, lastName = "Lovelace") => ({
  employeeId: "40000000-0000-0000-0000-0000000000a1",
  email: "ada@a-square.org",
  firstName: "Ada",
  lastName,
  status,
});

const fetchMeWith = (payload: unknown) => () => Promise.resolve(parseCurrentEmployee(payload));

describe("checkSession (what AuthGate acts on)", () => {
  it("Active: renders the app", async () => {
    const result = await checkSession(fetchMeWith(me("Active")));
    assert.equal(result.kind, "active");
    if (result.kind === "active") {
      assert.equal(result.employee.email, "ada@a-square.org");
    }
  });

  it("Active with a single-word name (lastName is empty): still renders", async () => {
    assert.equal((await checkSession(fetchMeWith(me("Active", "")))).kind, "active");
  });

  for (const status of ["PendingOnboarding", "Deactivated"] as const) {
    it(`${status}: valid session, inactive account => redirect, no app`, async () => {
      assert.deepEqual(await checkSession(fetchMeWith(me(status))), { kind: "inactive", status });
    });
  }

  it("a 401 from /me is unknown, not inactive", async () => {
    const result = await checkSession(() => Promise.reject(new InternalApiError("no session", 401)));
    assert.deepEqual(result, { kind: "unknown" });
  });

  it("a network failure is unknown, not inactive", async () => {
    const result = await checkSession(() => Promise.reject(new InternalApiError("unreachable", 0)));
    assert.deepEqual(result, { kind: "unknown" });
  });

  it("an unparsable status is unknown (contract violation), not inactive", async () => {
    assert.deepEqual(await checkSession(fetchMeWith(me("Suspended"))), { kind: "unknown" });
  });
});
