export interface ValidateActivationRequest {
  token: string;
}

export interface ValidateActivationSuccessResponse {
  result: "ACTIVATION_VALID";
  email: string;
}

export interface CompleteActivationRequest {
  password: string;
}

export interface CompleteActivationSuccessResponse {
  result: "MFA_ENROLLMENT_REQUIRED";
  mfaEnrollmentToken: string;
}

export interface ActivationErrorResponse {
  result:
    | "INVALID_ACTIVATION"
    | "ACTIVATION_PROOF_MISSING"
    | "VALIDATION_ERROR"
    | "NETWORK_ERROR"
    | "SERVER_ERROR";
  message: string;
}

export type ValidateActivationResponse =
  | ValidateActivationSuccessResponse
  | ActivationErrorResponse;

export type CompleteActivationResponse =
  | CompleteActivationSuccessResponse
  | ActivationErrorResponse;
