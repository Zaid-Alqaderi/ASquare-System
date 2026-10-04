import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireResult, requireString } from "../guards";
import type { LoginResponse } from "../types/login.types";

const LOGIN_ERROR_RESULTS = [
  "INVALID_CREDENTIALS",
  "ACCOUNT_LOCKED",
  "ACCOUNT_INACTIVE",
  "VALIDATION_ERROR",
  "SERVER_ERROR",
] as const;

export function parseLoginResponse(
  payload: unknown,
  _status: number,
): LoginResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError("Login payload was not an object.");
  }

  if (payload.result === "MFA_REQUIRED") {
    return {
      result: "MFA_REQUIRED",
      mfaPendingProof: requireString(
        payload.mfaPendingProof,
        "mfaPendingProof",
      ),
    };
  }

  if (payload.result === "ALREADY_AUTHENTICATED") {
    return {
      result: "ALREADY_AUTHENTICATED",
      continueUrl: requireString(payload.continueUrl, "continueUrl"),
    };
  }

  const result = requireResult(payload.result, LOGIN_ERROR_RESULTS);

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}
