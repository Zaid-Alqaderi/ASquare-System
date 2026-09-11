import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireResult, requireString } from "../guards";
import type { ValidateEnrollmentResponse } from "../types/enrollment.types";

const VALIDATE_ENROLLMENT_ERROR_RESULTS = [
  "INVALID_ENROLLMENT",
  "ENROLLMENT_PROOF_MISSING",
  "INVALID_PROOF",
  "VALIDATION_ERROR",
  "SERVER_ERROR",
] as const;

export function parseValidateEnrollmentResponse(
  payload: unknown,
  _status: number,
): ValidateEnrollmentResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError(
      "Validate-enrollment payload was not an object.",
    );
  }

  if (payload.result === "ENROLLMENT_VALID") {
    if ("enrollmentProof" in payload || "mfaEnrollmentProof" in payload) {
      throw new ApiIntegrityError(
        "Validate-enrollment payload leaked enrollmentProof.",
      );
    }

    return { result: "ENROLLMENT_VALID" };
  }

  const result = requireResult(
    payload.result,
    VALIDATE_ENROLLMENT_ERROR_RESULTS,
  );

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}
