import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { ApiIntegrityError } from "../errors/api.errors";
import { parseLoginResponse } from "../parsers/login.parse";
import { parseResetPasswordResponse } from "../parsers/reset-password.parse";
import { parseActivateAccountResponse } from "../parsers/activate-account.parse";
import { parseForgotPasswordResponse } from "../parsers/forgot-password.parse";

describe("parseLoginResponse", () => {
  it("parses an MFA_REQUIRED payload", () => {
    const parsed = parseLoginResponse(
      { result: "MFA_REQUIRED", mfaPendingProof: "proof-1" },
      200,
    );

    assert.deepEqual(parsed, {
      result: "MFA_REQUIRED",
      mfaPendingProof: "proof-1",
    });
  });

  it("parses an INVALID_CREDENTIALS payload", () => {
    const parsed = parseLoginResponse(
      { result: "INVALID_CREDENTIALS", message: "Wrong email or password." },
      401,
    );

    assert.deepEqual(parsed, {
      result: "INVALID_CREDENTIALS",
      message: "Wrong email or password.",
    });
  });

  it("rejects a non-object payload", () => {
    assert.throws(
      () => parseLoginResponse(null, 200),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });

  it("rejects MFA_REQUIRED without a proof", () => {
    assert.throws(
      () => parseLoginResponse({ result: "MFA_REQUIRED" }, 200),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("parseResetPasswordResponse", () => {
  it("parses a SUCCESS payload", () => {
    const parsed = parseResetPasswordResponse(
      { result: "SUCCESS", message: "Password updated." },
      200,
    );

    assert.deepEqual(parsed, {
      result: "SUCCESS",
      message: "Password updated.",
    });
  });

  it("parses a TOKEN_EXPIRED payload", () => {
    const parsed = parseResetPasswordResponse(
      { result: "TOKEN_EXPIRED", message: "This link has expired." },
      400,
    );

    assert.deepEqual(parsed, {
      result: "TOKEN_EXPIRED",
      message: "This link has expired.",
    });
  });

  it("rejects a malformed payload", () => {
    assert.throws(
      () => parseResetPasswordResponse({ result: "SUCCESS" }, 200),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("parseActivateAccountResponse", () => {
  it("parses a SUCCESS payload", () => {
    const parsed = parseActivateAccountResponse(
      {
        result: "SUCCESS",
        enrollmentProof: "enroll-1",
        message: "Account activated.",
      },
      200,
    );

    assert.deepEqual(parsed, {
      result: "SUCCESS",
      enrollmentProof: "enroll-1",
      message: "Account activated.",
    });
  });

  it("rejects SUCCESS without an enrollment proof", () => {
    assert.throws(
      () =>
        parseActivateAccountResponse(
          { result: "SUCCESS", message: "Account activated." },
          200,
        ),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("parseForgotPasswordResponse", () => {
  it("treats an empty body as SUCCESS", () => {
    const parsed = parseForgotPasswordResponse(undefined, 204);

    assert.equal(parsed.result, "SUCCESS");
  });

  it("parses a SUCCESS object", () => {
    const parsed = parseForgotPasswordResponse(
      { result: "SUCCESS", message: "Check your email." },
      200,
    );

    assert.deepEqual(parsed, {
      result: "SUCCESS",
      message: "Check your email.",
    });
  });

  it("rejects a non-object payload", () => {
    assert.throws(
      () => parseForgotPasswordResponse("nope", 200),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});
