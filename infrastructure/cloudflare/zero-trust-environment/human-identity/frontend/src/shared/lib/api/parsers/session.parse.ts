import { ApiIntegrityError } from "../errors/api.errors";
import { isRecord, requireString } from "../guards";
import type { AuthSessionResponse } from "../types/session.types";

export function parseAuthSessionResponse(
  payload: unknown,
  _status: number,
): AuthSessionResponse {
  if (!isRecord(payload)) {
    throw new ApiIntegrityError("Session payload was not an object.");
  }

  if (payload.result === "AUTHENTICATED") {
    return {
      result: "AUTHENTICATED",
      continueUrl: requireString(payload.continueUrl, "continueUrl"),
    };
  }

  if (payload.result === "UNAUTHENTICATED") {
    return { result: "UNAUTHENTICATED" };
  }

  throw new ApiIntegrityError("Invalid session result.");
}
