import { TRANSPORT_MESSAGES } from "@/features/mfa/content/transport.content";
import type { MfaTransportError } from "@/features/mfa/types/shared";
import {
  ApiIntegrityError,
  ApiUnavailableError,
} from "@/shared/lib/api";

export function mapApiError(error: unknown): MfaTransportError {
  console.error("mfa frontend mapApiError", error);

  if (
    error instanceof ApiUnavailableError &&
    !(error instanceof ApiIntegrityError)
  ) {
    return {
      result: "NETWORK_ERROR",
      message: TRANSPORT_MESSAGES.networkError,
    };
  }

  return {
    result: "SERVER_ERROR",
    message: TRANSPORT_MESSAGES.serverError,
  };
}
