import { ApiIntegrityError } from "../errors/api.errors";
import {
  isRecord,
  requireResult,
  requireString,
  requireStringArray,
} from "../guards";
import type { ConfirmEnrollmentResponse } from "../types/confirm-enrollment.types";

const CONFIRM_ENROLLMENT_ERROR_RESULTS = [
  "INVALID_CODE",
  "INVALID_PROOF",
  "ENROLLMENT_PROOF_MISSING",
  "VALIDATION_ERROR",
  "SERVER_ERROR",
] as const;

export function parseConfirmEnrollmentResponse(
  payload: unknown,
): ConfirmEnrollmentResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError(
      "Confirm enrollment payload was not an object.",
    );
  }

  if (payload.result === "CONFIRMED") {
    return {
      result: "CONFIRMED",
      recoveryCodes: requireStringArray(payload.recoveryCodes, "recoveryCodes", 8),
    };
  }

  const result = requireResult(
    payload.result,
    CONFIRM_ENROLLMENT_ERROR_RESULTS,
  );

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}
