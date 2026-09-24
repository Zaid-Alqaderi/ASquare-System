import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireResult } from "../guards";
import type { ForgotPasswordResponse } from "../types/forgot-password.types";

export function parseForgotPasswordResponse(
  payload: unknown,
  _status: number,
): ForgotPasswordResponse {
  if (payload === undefined || payload === null) {
    return {
      result: "SUCCESS",
      message: "",
    };
  }

  if (!isRecord(payload)) {
    throw new ApiIntegrityError("Forgot-password payload was not an object.");
  }

  requireResult(payload.result, ["SUCCESS"]);

  return {
    result: "SUCCESS",
    message: typeof payload.message === "string" ? payload.message : "",
  };
}
