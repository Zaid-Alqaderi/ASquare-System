import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireResult, requireString } from "../guards";
import type { CompleteChallengeResponse } from "../types/complete-challenge.types";

const COMPLETE_CHALLENGE_ERROR_RESULTS = [
  "INVALID_CODE",
  "INVALID_PROOF",
  "PENDING_MISSING",
  "EXPIRED",
  "WORKER_AUTH_FAILED",
  "UNAVAILABLE",
  "VALIDATION_ERROR",
  "NETWORK_ERROR",
  "SERVER_ERROR",
] as const;

export function parseCompleteChallengeResponse(
  payload: unknown,
): CompleteChallengeResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError(
      "Complete challenge payload was not an object.",
    );
  }

  if (payload.result === "SIGNED_IN") {
    return {
      result: "SIGNED_IN",
      accessToken: requireString(payload.accessToken, "accessToken"),
      refreshToken: requireString(payload.refreshToken, "refreshToken"),
    };
  }

  const result = requireResult(
    payload.result,
    COMPLETE_CHALLENGE_ERROR_RESULTS,
  );

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}
