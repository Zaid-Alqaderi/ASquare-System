import { TRANSPORT_MESSAGES } from "@/features/auth/content/transport.content";
import type { AuthTransportError } from "@/features/auth/types/shared";
import {
  ApiIntegrityError,
  ApiUnavailableError,
} from "@/shared/lib/api";

export function mapApiError(error: unknown): AuthTransportError {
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
