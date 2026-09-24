export interface ConfirmEnrollmentRequest {
  proof: string;
  challengeId: string;
  code: string;
}

export interface ConfirmEnrollmentSuccessResponse {
  result: "CONFIRMED";
  recoveryCodes: string[];
}

export interface ConfirmEnrollmentErrorResponse {
  result:
    | "INVALID_CODE"
    | "INVALID_PROOF"
    | "ENROLLMENT_PROOF_MISSING"
    | "VALIDATION_ERROR"
    | "NETWORK_ERROR"
    | "SERVER_ERROR";
  message: string;
}

export type ConfirmEnrollmentResponse =
  | ConfirmEnrollmentSuccessResponse
  | ConfirmEnrollmentErrorResponse;
