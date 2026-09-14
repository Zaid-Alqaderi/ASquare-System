import assert from "node:assert/strict";
import { afterEach, describe, it } from "node:test";
import { mutate } from "./mutation";
import { ApiUnavailableError } from "../errors/api.errors";

const originalFetch = globalThis.fetch;
const env = process.env as Record<string, string | undefined>;
const ORIGINAL_NODE_ENV = env.NODE_ENV;
const ORIGINAL_API_URL = env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL;

afterEach(() => {
  globalThis.fetch = originalFetch;

  if (ORIGINAL_NODE_ENV === undefined) {
    delete env.NODE_ENV;
  } else {
    env.NODE_ENV = ORIGINAL_NODE_ENV;
  }

  if (ORIGINAL_API_URL === undefined) {
    delete env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL;
  } else {
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = ORIGINAL_API_URL;
  }
});

describe("mutate", () => {
  it("posts JSON and parses the response body", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "https://identity.example.test";

    let capturedUrl: string | undefined;
    let capturedInit: RequestInit | undefined;
    globalThis.fetch = (async (
      input: RequestInfo | URL,
      init?: RequestInit,
    ) => {
      capturedUrl = String(input);
      capturedInit = init;
      return new Response(
        JSON.stringify({
          result: "MFA_REQUIRED",
          mfaPendingProof: "proof-1",
        }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      );
    }) as typeof fetch;

    const response = await mutate<{ email: string }, { proof: string }>({
      path: "/api/auth/login",
      body: { email: "ada@example.com" },
      parse: (payload) => {
        const record = payload as { mfaPendingProof: string };
        return { proof: record.mfaPendingProof };
      },
    });

    assert.equal(response.proof, "proof-1");
    assert.equal(capturedUrl, "https://identity.example.test/api/auth/login");
    assert.equal(capturedInit?.method, "POST");
    assert.equal(capturedInit?.body, JSON.stringify({ email: "ada@example.com" }));

    const headers = new Headers(capturedInit?.headers);
    assert.equal(headers.get("Content-Type"), "application/json");
    assert.equal(headers.get("Accept"), "application/json");
    assert.equal(capturedInit?.credentials, "include");
  });

  it("posts same-origin paths without joining the Worker base URL", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "https://identity.example.test";

    let capturedUrl: string | undefined;
    globalThis.fetch = (async (input: RequestInfo | URL) => {
      capturedUrl = String(input);
      return new Response(
        JSON.stringify({
          result: "MFA_ENROLLMENT_REQUIRED",
          mfaEnrollmentToken: "token-1",
        }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      );
    }) as typeof fetch;

    await mutate<{ password: string }, unknown>({
      path: "/api/activation/complete",
      body: { password: "CorrectHorse-12" },
      sameOrigin: true,
      parse: (payload) => payload,
    });

    assert.equal(capturedUrl, "/api/activation/complete");
  });

  it("parses a 4xx JSON body instead of throwing", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "https://identity.example.test";

    globalThis.fetch = (async () =>
      new Response(
        JSON.stringify({
          result: "INVALID_CREDENTIALS",
          message: "Wrong email or password.",
        }),
        { status: 401, headers: { "Content-Type": "application/json" } },
      )) as typeof fetch;

    const response = await mutate<
      { email: string },
      { result: string; status: number }
    >({
      path: "/api/auth/login",
      body: { email: "ada@example.com" },
      parse: (payload, status) => {
        const record = payload as { result: string };
        return { result: record.result, status };
      },
    });

    assert.equal(response.result, "INVALID_CREDENTIALS");
    assert.equal(response.status, 401);
  });

  it("throws ApiUnavailableError on network failure", async () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "https://identity.example.test";

    globalThis.fetch = (async () => {
      throw new Error("network down");
    }) as typeof fetch;

    await assert.rejects(
      () =>
        mutate<{ email: string }, unknown>({
          path: "/api/auth/login",
          body: { email: "ada@example.com" },
          parse: (payload) => payload,
        }),
      (error: unknown) => error instanceof ApiUnavailableError,
    );
  });
});
