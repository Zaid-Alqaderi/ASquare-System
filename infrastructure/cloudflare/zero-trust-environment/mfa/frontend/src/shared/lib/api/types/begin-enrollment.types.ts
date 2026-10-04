export interface BeginEnrollmentRequest {
  proof: string;
}

export interface BeginEnrollmentReadyResponse {
  result: "READY";
  enrollmentId: string;
  sharedSecret: string;
  challengeId: string;
  otpauthUrl: string;
}

export interface BeginEnrollmentErrorResponse {
  result: "INVALID_PROOF" | "VALIDATION_ERROR" | "NETWORK_ERROR" | "SERVER_ERROR";
  message: string;
}

export type BeginEnrollmentResponse =
  | BeginEnrollmentReadyResponse
  | BeginEnrollmentErrorResponse;
