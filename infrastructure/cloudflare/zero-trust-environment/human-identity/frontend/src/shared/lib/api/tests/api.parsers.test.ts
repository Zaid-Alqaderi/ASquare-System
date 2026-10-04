import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { ApiIntegrityError } from "../errors/api.errors";
import { parseLoginResponse } from "../parsers/login.parse";
import { parseResetPasswordResponse } from "../parsers/reset-password.parse";
import { parseCompleteActivationResponse, parseValidateActivationResponse } from "../parsers/activate-account.parse";
import { parseForgotPasswordResponse } from "../parsers/forgot-password.parse";
import { parseAuthSessionResponse } from "../parsers/session.parse";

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

  it("parses an ALREADY_AUTHENTICATED payload", () => {
    const parsed = parseLoginResponse(
      {
        result: "ALREADY_AUTHENTICATED",
        continueUrl: "http://localhost:8788/challenge",
      },
      200,
    );

    assert.deepEqual(parsed, {
      result: "ALREADY_AUTHENTICATED",
      continueUrl: "http://localhost:8788/challenge",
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

describe("parseValidateActivationResponse", () => {
  it("parses an ACTIVATION_VALID payload", () => {
    const parsed = parseValidateActivationResponse(
      {
        result: "ACTIVATION_VALID",
        email: "employee@a-square.org",
      },
      200,
    );

    assert.deepEqual(parsed, {
      result: "ACTIVATION_VALID",
      email: "employee@a-square.org",
    });
  });

  it("parses an INVALID_ACTIVATION payload", () => {
    const parsed = parseValidateActivationResponse(
      {
        result: "INVALID_ACTIVATION",
        message: "This activation link is invalid or has expired.",
      },
      400,
    );

    assert.deepEqual(parsed, {
      result: "INVALID_ACTIVATION",
      message: "This activation link is invalid or has expired.",
    });
  });

  it("rejects ACTIVATION_VALID when activationProof is present", () => {
    assert.throws(
      () =>
        parseValidateActivationResponse(
          {
            result: "ACTIVATION_VALID",
            email: "employee@a-square.org",
            activationProof: "proof-1",
          },
          200,
        ),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("parseCompleteActivationResponse", () => {
  it("parses an MFA_ENROLLMENT_REQUIRED payload", () => {
    const parsed = parseCompleteActivationResponse(
      {
        result: "MFA_ENROLLMENT_REQUIRED",
        mfaEnrollmentToken: "enroll-1",
      },
      200,
    );

    assert.deepEqual(parsed, {
      result: "MFA_ENROLLMENT_REQUIRED",
      mfaEnrollmentToken: "enroll-1",
    });
  });

  it("parses an ACTIVATION_PROOF_MISSING payload", () => {
    const parsed = parseCompleteActivationResponse(
      {
        result: "ACTIVATION_PROOF_MISSING",
        message: "This activation link is invalid or has expired.",
      },
      400,
    );

    assert.deepEqual(parsed, {
      result: "ACTIVATION_PROOF_MISSING",
      message: "This activation link is invalid or has expired.",
    });
  });

  it("rejects MFA_ENROLLMENT_REQUIRED without a token", () => {
    assert.throws(
      () => parseCompleteActivationResponse({ result: "MFA_ENROLLMENT_REQUIRED" }, 200),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });

  it("rejects MFA_ENROLLMENT_REQUIRED when an enrollment proof is present", () => {
    assert.throws(
      () =>
        parseCompleteActivationResponse(
          {
            result: "MFA_ENROLLMENT_REQUIRED",
            mfaEnrollmentToken: "enroll-1",
            mfaEnrollmentProof: "jwt",
          },
          200,
        ),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
    assert.throws(
      () =>
        parseCompleteActivationResponse(
          {
            result: "MFA_ENROLLMENT_REQUIRED",
            mfaEnrollmentToken: "enroll-1",
            enrollmentProof: "jwt",
          },
          200,
        ),
      (error: unknown) => error instanceof ApiIntegrityError,
    );
  });
});

describe("parseAuthSessionResponse", () => {
  it("parses AUTHENTICATED", () => {
    const parsed = parseAuthSessionResponse(
      {
        result: "AUTHENTICATED",
        continueUrl: "http://localhost:8788/challenge",
      },
      200,
    );

    assert.deepEqual(parsed, {
      result: "AUTHENTICATED",
      continueUrl: "http://localhost:8788/challenge",
    });
  });

  it("parses UNAUTHENTICATED", () => {
    const parsed = parseAuthSessionResponse({ result: "UNAUTHENTICATED" }, 200);
    assert.deepEqual(parsed, { result: "UNAUTHENTICATED" });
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
