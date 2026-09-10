import type {
  BeginEnrollmentRequest,
  BeginEnrollmentResponse,
} from "../types/begin-enrollment.types";
import type {
  CompleteChallengeRequest,
  CompleteChallengeResponse,
} from "../types/complete-challenge.types";
import type {
  ConfirmEnrollmentRequest,
  ConfirmEnrollmentResponse,
} from "../types/confirm-enrollment.types";

export const MOCK_TOTP_CODE = "123456";
export const MOCK_RECOVERY_CODE = "A1B2C3D4E5";
export const MOCK_SHARED_SECRET = "JBSWY3DPEHPK3PXP";
export const MOCK_ENROLLMENT_ID = "00000000-0000-4000-8000-000000000001";
export const MOCK_CHALLENGE_ID = "00000000-0000-4000-8000-000000000002";
export const MOCK_INVALID_PROOF_MESSAGE =
  "This verification session is no longer valid. Sign in again to continue.";
export const MOCK_INVALID_CODE_MESSAGE =
  "That code is incorrect. Try again.";
export const MOCK_RECOVERY_CODES = [
  "A1B2C3D4E5",
  "F6G7H8I9J0",
  "K1L2M3N4O5",
  "P6Q7R8S9T0",
  "U1V2W3X4Y5",
  "Z6A7B8C9D0",
  "E1F2G3H4I5",
  "J6K7L8M9N0",
] as const;

export function buildMockOtpauthUrl(secret: string) {
  return `otpauth://totp/A%20Square:work?secret=${secret}&issuer=A%20Square&algorithm=SHA1&digits=6&period=30`;
}

function hasProof(proof: string) {
  return proof.trim().length > 0;
}

function normalizeCode(code: string) {
  return code.replace(/[\s-]/g, "").toUpperCase();
}

export async function mockBeginEnrollment(
  body: BeginEnrollmentRequest,
): Promise<BeginEnrollmentResponse> {
  if (!hasProof(body.proof)) {
    return {
      result: "INVALID_PROOF",
      message: MOCK_INVALID_PROOF_MESSAGE,
    };
  }

  return {
    result: "READY",
    enrollmentId: MOCK_ENROLLMENT_ID,
    sharedSecret: MOCK_SHARED_SECRET,
    challengeId: MOCK_CHALLENGE_ID,
    otpauthUrl: buildMockOtpauthUrl(MOCK_SHARED_SECRET),
  };
}

export async function mockConfirmEnrollment(
  body: ConfirmEnrollmentRequest,
): Promise<ConfirmEnrollmentResponse> {
  if (!hasProof(body.proof)) {
    return {
      result: "INVALID_PROOF",
      message: MOCK_INVALID_PROOF_MESSAGE,
    };
  }

  if (normalizeCode(body.code) !== MOCK_TOTP_CODE) {
    return {
      result: "INVALID_CODE",
      message: MOCK_INVALID_CODE_MESSAGE,
    };
  }

  return {
    result: "CONFIRMED",
    recoveryCodes: [...MOCK_RECOVERY_CODES],
  };
}

export async function mockCompleteChallenge(
  body: CompleteChallengeRequest,
): Promise<CompleteChallengeResponse> {
  if (!hasProof(body.proof)) {
    return {
      result: "INVALID_PROOF",
      message: MOCK_INVALID_PROOF_MESSAGE,
    };
  }

  const code = normalizeCode(body.code);

  if (code === MOCK_TOTP_CODE || code === MOCK_RECOVERY_CODE) {
    return { result: "SIGNED_IN" };
  }

  return {
    result: "INVALID_CODE",
    message: MOCK_INVALID_CODE_MESSAGE,
  };
}
