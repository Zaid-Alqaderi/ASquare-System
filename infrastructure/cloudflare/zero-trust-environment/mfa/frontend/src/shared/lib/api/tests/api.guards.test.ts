import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { ApiIntegrityError } from "../errors/api.errors";
import {
  isRecord,
  requireResult,
  requireString,
  requireStringArray,
} from "../guards/api.guards";

describe("isRecord", () => {
  it("accepts plain objects", () => {
    assert.equal(isRecord({ result: "SIGNED_IN" }), true);
  });

  it("rejects arrays, null, and primitives", () => {
    assert.equal(isRecord([]), false);
    assert.equal(isRecord(null), false);
    assert.equal(isRecord("ok"), false);
  });
});

describe("requireString", () => {
  it("returns a string field", () => {
    assert.equal(requireString("proof", "proof"), "proof");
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
      requireResult("SIGNED_IN", ["SIGNED_IN", "INVALID_CODE"]),
      "SIGNED_IN",
    );
  });

  it("rejects a result code outside the allowed set", () => {
    assert.throws(
      () => requireResult("NETWORK_ERROR", ["SIGNED_IN"]),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("requireStringArray", () => {
  it("returns an array of the expected length", () => {
    assert.deepEqual(requireStringArray(["a", "b"], "codes", 2), ["a", "b"]);
  });

  it("rejects the wrong length", () => {
    assert.throws(
      () => requireStringArray(["a"], "codes", 2),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});
