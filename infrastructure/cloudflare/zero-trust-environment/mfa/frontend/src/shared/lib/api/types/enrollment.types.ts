export interface ValidateEnrollmentRequest {
  token: string;
}

export interface ValidateEnrollmentSuccessResponse {
  result: "ENROLLMENT_VALID";
}

export interface SetupEnrollmentRequest {}

export interface CompleteEnrollmentRequest {
  code: string;
}

export interface EnrollmentErrorResponse {
  result:
    | "INVALID_ENROLLMENT"
    | "ENROLLMENT_PROOF_MISSING"
    | "INVALID_PROOF"
    | "INVALID_CODE"
    | "VALIDATION_ERROR"
    | "NETWORK_ERROR"
    | "SERVER_ERROR";
  message: string;
}

export type ValidateEnrollmentResponse =
  | ValidateEnrollmentSuccessResponse
  | EnrollmentErrorResponse;
