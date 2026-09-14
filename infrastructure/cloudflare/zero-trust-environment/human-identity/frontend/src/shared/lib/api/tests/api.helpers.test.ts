import assert from "node:assert/strict";
import { afterEach, describe, it } from "node:test";
import {
  getApiBaseUrl,
  joinApiUrl,
  resolveRequestUrl,
} from "../client/api-client.helpers";
import { ApiConfigurationError } from "../errors/api.errors";

const env = process.env as Record<string, string | undefined>;
const ORIGINAL_NODE_ENV = env.NODE_ENV;
const ORIGINAL_API_URL = env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL;

afterEach(() => {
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

describe("getApiBaseUrl", () => {
  it("uses the approved local default in non-production development", () => {
    env.NODE_ENV = "development";
    delete env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL;

    assert.equal(getApiBaseUrl(), "http://localhost:8787");
  });

  it("normalizes a configured development URL", () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "http://localhost:8787/";

    assert.equal(getApiBaseUrl(), "http://localhost:8787");
  });

  it("requires NEXT_PUBLIC_HUMAN_IDENTITY_API_URL in production", () => {
    env.NODE_ENV = "production";
    delete env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL;

    assert.throws(
      () => getApiBaseUrl(),
      (error: unknown) => error instanceof ApiConfigurationError,
    );
  });

  it("accepts a valid configured production URL without exposing it in the error", () => {
    env.NODE_ENV = "production";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "https://identity.example.test";

    assert.equal(getApiBaseUrl(), "https://identity.example.test");
  });

  it("rejects invalid configured URLs without echoing the configured value", () => {
    env.NODE_ENV = "production";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "not-a-valid-url";

    assert.throws(
      () => getApiBaseUrl(),
      (error: unknown) => {
        assert.ok(error instanceof ApiConfigurationError);
        assert.equal(error.message, "API configuration is invalid.");
        assert.doesNotMatch(error.message, /not-a-valid-url/);
        return true;
      },
    );
  });

  it("rejects URLs with embedded credentials", () => {
    env.NODE_ENV = "production";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL =
      "https://user:secret@identity.example.test";

    assert.throws(
      () => getApiBaseUrl(),
      (error: unknown) => error instanceof ApiConfigurationError,
    );
  });
});

describe("joinApiUrl", () => {
  it("strips trailing slashes from the path segment", () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "http://localhost:8787";

    const url = joinApiUrl("/api/auth/login/");
    assert.equal(url.href, "http://localhost:8787/api/auth/login");
  });
});

describe("resolveRequestUrl", () => {
  it("returns a relative path when sameOrigin is true", () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "https://identity.example.test";

    assert.equal(
      resolveRequestUrl("/api/activation/complete", true),
      "/api/activation/complete",
    );
  });

  it("joins the Worker origin when sameOrigin is false", () => {
    env.NODE_ENV = "development";
    env.NEXT_PUBLIC_HUMAN_IDENTITY_API_URL = "https://identity.example.test";

    assert.equal(
      String(resolveRequestUrl("/api/activation/complete")),
      "https://identity.example.test/api/activation/complete",
    );
  });
});
