import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireResult, requireString } from "../guards";
import type {
  CompleteActivationResponse,
  ValidateActivationResponse,
} from "../types/activate-account.types";

const ACTIVATION_ERROR_RESULTS = [
  "INVALID_ACTIVATION",
  "ACTIVATION_PROOF_MISSING",
  "VALIDATION_ERROR",
  "SERVER_ERROR",
] as const;

export function parseValidateActivationResponse(
  payload: unknown,
  _status: number,
): ValidateActivationResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError("Validate-activation payload was not an object.");
  }

  if (payload.result === "ACTIVATION_VALID") {
    if ("activationProof" in payload) {
      throw new ApiIntegrityError(
        "Validate-activation payload leaked activationProof.",
      );
    }

    return {
      result: "ACTIVATION_VALID",
      email: requireString(payload.email, "email"),
    };
  }

  const result = requireResult(payload.result, ACTIVATION_ERROR_RESULTS);

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}

export function parseCompleteActivationResponse(
  payload: unknown,
  _status: number,
): CompleteActivationResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError("Complete-activation payload was not an object.");
  }

  if (payload.result === "MFA_ENROLLMENT_REQUIRED") {
    if ("mfaEnrollmentProof" in payload || "enrollmentProof" in payload) {
      throw new ApiIntegrityError(
        "Complete-activation payload leaked an enrollment proof.",
      );
    }

    return {
      result: "MFA_ENROLLMENT_REQUIRED",
      mfaEnrollmentToken: requireString(
        payload.mfaEnrollmentToken,
        "mfaEnrollmentToken",
      ),
    };
  }

  const result = requireResult(payload.result, ACTIVATION_ERROR_RESULTS);

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}
