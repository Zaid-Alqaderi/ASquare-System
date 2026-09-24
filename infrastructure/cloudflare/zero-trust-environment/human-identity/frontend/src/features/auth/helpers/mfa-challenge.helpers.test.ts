import assert from "node:assert/strict";
import { afterEach, describe, it } from "node:test";
import {
  MFA_FRONTEND_URL,
  MFA_WORKER_URL,
  MFA_HANDOFF_PATH,
  MFA_CHALLENGE_PATH,
} from "../config";
import {
  ApiIntegrityError,
  ApiUnavailableError,
} from "../../../shared/lib/api/errors";
import {
  buildMfaChallengeUrl,
  buildMfaHandoffRequest,
  buildMfaHandoffUrl,
  continueToMfaChallenge,
} from "./mfa-challenge.helpers";

const originalFetch = globalThis.fetch;
const originalWindow = globalThis.window;

function asRequest(input: RequestInfo | URL, init?: RequestInit): Request {
  return input instanceof Request ? input : new Request(input, init);
}

afterEach(() => {
  globalThis.fetch = originalFetch;

  if (originalWindow === undefined) {
    Reflect.deleteProperty(globalThis, "window");
  } else {
    Object.defineProperty(globalThis, "window", {
      configurable: true,
      writable: true,
      value: originalWindow,
    });
  }
});

describe("buildMfaHandoffUrl", () => {
  it("resolves the handoff path against the public MFA Worker origin", () => {
    assert.equal(
      buildMfaHandoffUrl(),
      new URL(MFA_HANDOFF_PATH, MFA_WORKER_URL).toString(),
    );
    assert.match(buildMfaHandoffUrl(), /\/api\/handoff$/);
    assert.doesNotMatch(buildMfaHandoffUrl(), /\/challenge/);
  });
});

describe("buildMfaChallengeUrl", () => {
  it("resolves the challenge path against the MFA frontend origin", () => {
    assert.equal(
      buildMfaChallengeUrl(),
      new URL(MFA_CHALLENGE_PATH, MFA_FRONTEND_URL).toString(),
    );
    assert.match(buildMfaChallengeUrl(), /\/challenge$/);
  });
});

describe("buildMfaHandoffRequest", () => {
  it("posts the proof only in the Authorization Bearer header", () => {
    const proof = "mfa-pending-proof.jwt";
    const request = buildMfaHandoffRequest(proof);

    assert.equal(request.method, "POST");
    assert.equal(request.url, buildMfaHandoffUrl());
    assert.equal(request.headers.get("Accept"), "application/json");
    assert.equal(request.headers.get("Authorization"), `Bearer ${proof}`);
    assert.equal(request.cache, "no-store");
    assert.equal(request.credentials, "include");
    assert.equal(request.url.includes(proof), false);
    assert.equal(request.url.includes("?"), false);
  });
});

describe("continueToMfaChallenge", () => {
  it("navigates to the challenge URL only after a successful handoff", async () => {
    let assigned: string | undefined;
    let fetchedRequest: Request | undefined;

    Object.defineProperty(globalThis, "window", {
      configurable: true,
      writable: true,
      value: {
        location: {
          assign(url: string) {
            assigned = url;
          },
        },
      },
    });

    globalThis.fetch = (async (input: RequestInfo | URL, init?: RequestInit) => {
      fetchedRequest = asRequest(input, init);
      return new Response(null, { status: 204 });
    }) as typeof fetch;

    await continueToMfaChallenge("mfa-pending-proof.jwt");

    assert.equal(fetchedRequest?.method, "POST");
    assert.equal(fetchedRequest?.url, buildMfaHandoffUrl());
    assert.equal(
      fetchedRequest?.headers.get("Authorization"),
      "Bearer mfa-pending-proof.jwt",
    );
    assert.equal(fetchedRequest?.credentials, "include");
    assert.equal(assigned, buildMfaChallengeUrl());
  });

  it("throws ApiUnavailableError and does not navigate when fetch fails", async () => {
    let assigned: string | undefined;

    Object.defineProperty(globalThis, "window", {
      configurable: true,
      writable: true,
      value: {
        location: {
          assign(url: string) {
            assigned = url;
          },
        },
      },
    });

    globalThis.fetch = (async () => {
      throw new TypeError("network down");
    }) as typeof fetch;

    await assert.rejects(
      () => continueToMfaChallenge("mfa-pending-proof.jwt"),
      (error: unknown) => error instanceof ApiUnavailableError,
    );
    assert.equal(assigned, undefined);
  });

  it("throws ApiIntegrityError and does not navigate on a non-OK response", async () => {
    let assigned: string | undefined;

    Object.defineProperty(globalThis, "window", {
      configurable: true,
      writable: true,
      value: {
        location: {
          assign(url: string) {
            assigned = url;
          },
        },
      },
    });

    globalThis.fetch = (async () =>
      new Response(null, { status: 401 })) as typeof fetch;

    await assert.rejects(
      () => continueToMfaChallenge("mfa-pending-proof.jwt"),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
    assert.equal(assigned, undefined);
  });
});
