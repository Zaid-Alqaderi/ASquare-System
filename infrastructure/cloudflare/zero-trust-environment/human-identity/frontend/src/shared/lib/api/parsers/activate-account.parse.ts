import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireResult, requireString } from "../guards";
import type { ActivateAccountResponse } from "../types/activate-account.types";

const ACTIVATE_ACCOUNT_ERROR_RESULTS = [
  "TOKEN_EXPIRED",
  "TOKEN_INVALID",
  "VALIDATION_ERROR",
  "SERVER_ERROR",
] as const;

export function parseActivateAccountResponse(
  payload: unknown,
  _status: number,
): ActivateAccountResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError("Activate-account payload was not an object.");
  }

  if (payload.result === "SUCCESS") {
    return {
      result: "SUCCESS",
      enrollmentProof: requireString(
        payload.enrollmentProof,
        "enrollmentProof",
      ),
      message: requireString(payload.message, "message"),
    };
  }

  const result = requireResult(payload.result, ACTIVATE_ACCOUNT_ERROR_RESULTS);

  return {
    result,
    message: requireString(payload.message, "message"),
  };
}
