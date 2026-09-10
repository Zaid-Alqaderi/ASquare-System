export interface CompleteChallengeRequest {
  proof: string;
  code: string;
}

export interface CompleteChallengeSuccessResponse {
  result: "SIGNED_IN";
}

export interface CompleteChallengeErrorResponse {
  result:
    | "INVALID_CODE"
    | "INVALID_PROOF"
    | "VALIDATION_ERROR"
    | "NETWORK_ERROR"
    | "SERVER_ERROR";
  message: string;
}

export type CompleteChallengeResponse =
  | CompleteChallengeSuccessResponse
  | CompleteChallengeErrorResponse;
