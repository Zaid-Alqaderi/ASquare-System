import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireResult, requireString } from "../guards";
import type { BeginEnrollmentResponse } from "../types/begin-enrollment.types";

const BEGIN_ENROLLMENT_ERROR_RESULTS = [
  "INVALID_PROOF",
  "VALIDATION_ERROR",
  "SERVER_ERROR",
] as const;

export function parseBeginEnrollmentResponse(
  payload: unknown,
): BeginEnrollmentResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError("Begin enrollment payload was not an object.");
  }

  if (payload.result === "READY") {
    return {
      result: "READY",
      enrollmentId: requireString(payload.enrollmentId, "enrollmentId"),
      sharedSecret: requireString(payload.sharedSecret, "sharedSecret"),
      challengeId: requireString(payload.challengeId, "challengeId"),
      otpauthUrl: requireString(payload.otpauthUrl, "otpauthUrl"),
    };
  }

  const result = requireResult(payload.result, BEGIN_ENROLLMENT_ERROR_RESULTS);

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}
