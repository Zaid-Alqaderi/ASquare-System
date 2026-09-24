export interface CompleteChallengeRequest {
  code: string;
}

export interface CompleteChallengeSuccessResponse {
  result: "SIGNED_IN";
  accessToken: string;
  refreshToken: string;
}

export interface CompleteChallengeErrorResponse {
  result:
    | "INVALID_CODE"
    | "INVALID_PROOF"
    | "PENDING_MISSING"
    | "EXPIRED"
    | "WORKER_AUTH_FAILED"
    | "UNAVAILABLE"
    | "VALIDATION_ERROR"
    | "NETWORK_ERROR"
    | "SERVER_ERROR";
  message: string;
}

export type CompleteChallengeResponse =
  | CompleteChallengeSuccessResponse
  | CompleteChallengeErrorResponse;
