import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireResult, requireString } from "../guards";
import type { ResetPasswordResponse } from "../types/reset-password.types";

const RESET_PASSWORD_ERROR_RESULTS = [
  "TOKEN_EXPIRED",
  "TOKEN_INVALID",
  "VALIDATION_ERROR",
  "SERVER_ERROR",
] as const;

export function parseResetPasswordResponse(
  payload: unknown,
  _status: number,
): ResetPasswordResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError("Reset-password payload was not an object.");
  }

  if (payload.result === "SUCCESS") {
    return {
      result: "SUCCESS",
      message: requireString(payload.message, "message"),
    };
  }

  const result = requireResult(payload.result, RESET_PASSWORD_ERROR_RESULTS);

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}
