import assert from "node:assert/strict";
import { afterEach, describe, it } from "node:test";
import { mutate } from "./mutation";
import { ApiUnavailableError } from "../errors/api.errors";

const originalFetch = globalThis.fetch;
const env = process.env as Record<string, string | undefined>;
const ORIGINAL_NODE_ENV = env.NODE_ENV;
const ORIGINAL_API_URL = env.NEXT_PUBLIC_MFA_API_URL;

afterEach(() => {
  globalThis.fetch = originalFetch;

  if (ORIGINAL_NODE_ENV === undefined) {
    delete env.NODE_ENV;
  } else {
    env.NODE_ENV = ORIGINAL_NODE_ENV;
  }

  if (ORIGINAL_API_URL === undefined) {
    delete env.NEXT_PUBLIC_MFA_API_URL;
  } else {
    env.NEXT_PUBLIC_MFA_API_URL = ORIGINAL_API_URL;
  }
});

describe("mutate", () => {
  it("posts JSON and parses the response body", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_MFA_API_URL = "https://mfa.example.test";

    let capturedUrl: string | undefined;
    let capturedInit: RequestInit | undefined;
    globalThis.fetch = (async (
      input: RequestInfo | URL,
      init?: RequestInit,
    ) => {
      capturedUrl = String(input);
      capturedInit = init;
      return new Response(JSON.stringify({ result: "SIGNED_IN" }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }) as typeof fetch;

    const response = await mutate<{ code: string }, { result: string }>({
      path: "/api/mfa/challenges/complete",
      body: { code: "123456" },
      parse: (payload) => {
        const record = payload as { result: string };
        return { result: record.result };
      },
    });

    assert.equal(response.result, "SIGNED_IN");
    assert.equal(
      capturedUrl,
      "https://mfa.example.test/api/mfa/challenges/complete",
    );
    assert.equal(capturedInit?.method, "POST");
    assert.equal(capturedInit?.body, JSON.stringify({ code: "123456" }));

    const headers = new Headers(capturedInit?.headers);
    assert.equal(headers.get("Content-Type"), "application/json");
    assert.equal(headers.get("Accept"), "application/json");
  });

  it("posts same-origin paths without joining the Worker base URL", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_MFA_API_URL = "https://mfa.example.test";

    let capturedUrl: string | undefined;
    globalThis.fetch = (async (input: RequestInfo | URL) => {
      capturedUrl = String(input);
      return new Response(JSON.stringify({ result: "ENROLLMENT_VALID" }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }) as typeof fetch;

    await mutate<{ token: string }, unknown>({
      path: "/api/enrollment/validate",
      body: { token: "opaque-token" },
      sameOrigin: true,
      parse: (payload) => payload,
    });

    assert.equal(capturedUrl, "/api/enrollment/validate");
  });

  it("posts complete-challenge as JSON { code } on the same origin", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_MFA_API_URL = "https://mfa.example.test";

    let capturedUrl: string | undefined;
    let capturedInit: RequestInit | undefined;
    globalThis.fetch = (async (
      input: RequestInfo | URL,
      init?: RequestInit,
    ) => {
      capturedUrl = String(input);
      capturedInit = init;
      return new Response(JSON.stringify({ result: "SIGNED_IN" }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }) as typeof fetch;

    await mutate<{ code: string }, unknown>({
      path: "/api/mfa/challenges/complete",
      body: { code: "123456" },
      sameOrigin: true,
      parse: (payload) => payload,
    });

    assert.equal(capturedUrl, "/api/mfa/challenges/complete");
    assert.equal(capturedInit?.method, "POST");
    assert.equal(capturedInit?.body, JSON.stringify({ code: "123456" }));
    assert.equal(new URL("http://localhost/api/mfa/challenges/complete").search, "");
  });

  it("parses a 4xx JSON body instead of throwing", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_MFA_API_URL = "https://mfa.example.test";

    globalThis.fetch = (async () =>
      new Response(
        JSON.stringify({
          result: "INVALID_CODE",
          message: "Try again.",
        }),
        { status: 401, headers: { "Content-Type": "application/json" } },
      )) as typeof fetch;

    const response = await mutate<
      { code: string },
      { result: string; status: number }
    >({
      path: "/api/mfa/challenges/complete",
      body: { code: "000000" },
      parse: (payload, status) => {
        const record = payload as { result: string };
        return { result: record.result, status };
      },
    });

    assert.equal(response.result, "INVALID_CODE");
    assert.equal(response.status, 401);
  });

  it("throws ApiUnavailableError on network failure", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_MFA_API_URL = "https://mfa.example.test";

    globalThis.fetch = (async () => {
      throw new Error("network down");
    }) as typeof fetch;

    await assert.rejects(
      () =>
        mutate<{ code: string }, unknown>({
          path: "/api/mfa/challenges/complete",
          body: { code: "123456" },
          parse: (payload) => payload,
        }),
      (error: unknown) => error instanceof ApiUnavailableError,
    );
  });
});
