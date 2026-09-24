import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { ApiIntegrityError } from "../errors/api.errors";
import {
  isRecord,
  requireResult,
  requireString,
} from "../guards/api.guards";

describe("isRecord", () => {
  it("accepts plain objects", () => {
    assert.equal(isRecord({ result: "SUCCESS" }), true);
  });

  it("rejects arrays, null, and primitives", () => {
    assert.equal(isRecord([]), false);
    assert.equal(isRecord(null), false);
    assert.equal(isRecord("ok"), false);
  });
});

describe("requireString", () => {
  it("returns a string field", () => {
    assert.equal(requireString("proof", "mfaPendingProof"), "proof");
  });

  it("rejects a missing string field", () => {
    assert.throws(
      () => requireString(undefined, "message"),
      (error: unknown) => {
        assert.ok(error instanceof ApiIntegrityError);
        assert.match(error.message, /message/);
        return true;
      },
    );
  });
});

describe("requireResult", () => {
  it("returns an allowed result code", () => {
    assert.equal(
      requireResult("MFA_REQUIRED", ["MFA_REQUIRED", "INVALID_CREDENTIALS"]),
      "MFA_REQUIRED",
    );
  });

  it("rejects a result code outside the allowed set", () => {
    assert.throws(
      () => requireResult("NETWORK_ERROR", ["MFA_REQUIRED"]),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});
