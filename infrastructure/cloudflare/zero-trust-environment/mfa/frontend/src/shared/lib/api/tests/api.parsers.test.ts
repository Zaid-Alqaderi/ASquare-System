import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { ApiIntegrityError } from "../errors/api.errors";
import { parseBeginEnrollmentResponse } from "../parsers/begin-enrollment.parse";
import { parseCompleteChallengeResponse } from "../parsers/complete-challenge.parse";
import { parseConfirmEnrollmentResponse } from "../parsers/confirm-enrollment.parse";
import { parseValidateEnrollmentResponse } from "../parsers/validate-enrollment.parse";

describe("parseBeginEnrollmentResponse", () => {
  it("parses a READY payload", () => {
    const parsed = parseBeginEnrollmentResponse({
      result: "READY",
      enrollmentId: "enroll-1",
      sharedSecret: "SECRET",
      challengeId: "challenge-1",
      otpauthUrl: "otpauth://totp/A%20Square",
    });

    assert.deepEqual(parsed, {
      result: "READY",
      enrollmentId: "enroll-1",
      sharedSecret: "SECRET",
      challengeId: "challenge-1",
      otpauthUrl: "otpauth://totp/A%20Square",
    });
  });

  it("parses an INVALID_PROOF payload", () => {
    const parsed = parseBeginEnrollmentResponse({
      result: "INVALID_PROOF",
      message: "Login again.",
    });

    assert.deepEqual(parsed, {
      result: "INVALID_PROOF",
      message: "Login again.",
    });
  });

  it("rejects READY without a secret", () => {
    assert.throws(
      () =>
        parseBeginEnrollmentResponse({
          result: "READY",
          enrollmentId: "enroll-1",
          challengeId: "challenge-1",
          otpauthUrl: "otpauth://totp/A%20Square",
        }),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("parseConfirmEnrollmentResponse", () => {
  it("parses a CONFIRMED payload with eight codes", () => {
    const recoveryCodes = [
      "A1B2C3D4E5",
      "F6G7H8I9J0",
      "K1L2M3N4O5",
      "P6Q7R8S9T0",
      "U1V2W3X4Y5",
      "Z6A7B8C9D0",
      "E1F2G3H4I5",
      "J6K7L8M9N0",
    ];

    const parsed = parseConfirmEnrollmentResponse({
      result: "CONFIRMED",
      recoveryCodes,
    });

    assert.deepEqual(parsed, { result: "CONFIRMED", recoveryCodes });
  });

  it("rejects CONFIRMED without eight codes", () => {
    assert.throws(
      () =>
        parseConfirmEnrollmentResponse({
          result: "CONFIRMED",
          recoveryCodes: ["A1B2C3D4E5"],
        }),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("parseValidateEnrollmentResponse", () => {
  it("parses an ENROLLMENT_VALID payload", () => {
    const parsed = parseValidateEnrollmentResponse(
      { result: "ENROLLMENT_VALID" },
      200,
    );

    assert.deepEqual(parsed, { result: "ENROLLMENT_VALID" });
  });

  it("rejects ENROLLMENT_VALID when enrollmentProof is present", () => {
    assert.throws(
      () =>
        parseValidateEnrollmentResponse(
          {
            result: "ENROLLMENT_VALID",
            enrollmentProof: "jwt",
          },
          200,
        ),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("parseCompleteChallengeResponse", () => {
  it("parses a SIGNED_IN payload with session tokens", () => {
    const parsed = parseCompleteChallengeResponse({
      result: "SIGNED_IN",
      accessToken: "access-token",
      refreshToken: "refresh-token",
    });

    assert.deepEqual(parsed, {
      result: "SIGNED_IN",
      accessToken: "access-token",
      refreshToken: "refresh-token",
    });
  });

  it("rejects SIGNED_IN without session tokens", () => {
    assert.throws(
      () => parseCompleteChallengeResponse({ result: "SIGNED_IN" }),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });

  it("parses an INVALID_CODE payload", () => {
    const parsed = parseCompleteChallengeResponse({
      result: "INVALID_CODE",
      message: "Try again.",
    });

    assert.deepEqual(parsed, {
      result: "INVALID_CODE",
      message: "Try again.",
    });
  });

  it("parses PENDING_MISSING and WORKER_AUTH_FAILED", () => {
    assert.deepEqual(
      parseCompleteChallengeResponse({
        result: "PENDING_MISSING",
        message: "Sign in again.",
      }),
      { result: "PENDING_MISSING", message: "Sign in again." },
    );
    assert.deepEqual(
      parseCompleteChallengeResponse({
        result: "WORKER_AUTH_FAILED",
        message: "Worker auth failed.",
      }),
      { result: "WORKER_AUTH_FAILED", message: "Worker auth failed." },
    );
    assert.deepEqual(
      parseCompleteChallengeResponse({
        result: "EXPIRED",
        message: "Expired.",
      }),
      { result: "EXPIRED", message: "Expired." },
    );
    assert.deepEqual(
      parseCompleteChallengeResponse({
        result: "UNAVAILABLE",
        message: "Unavailable.",
      }),
      { result: "UNAVAILABLE", message: "Unavailable." },
    );
  });

  it("rejects a non-object payload", () => {
    assert.throws(
      () => parseCompleteChallengeResponse(null),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});
