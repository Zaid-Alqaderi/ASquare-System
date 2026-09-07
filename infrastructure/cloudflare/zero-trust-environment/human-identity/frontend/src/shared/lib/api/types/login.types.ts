export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginSuccessResponse {
  result: "MFA_REQUIRED";
  mfaPendingProof: string;
}

export interface LoginErrorResponse {
  result:
    | "INVALID_CREDENTIALS"
    | "ACCOUNT_LOCKED"
    | "ACCOUNT_INACTIVE"
    | "VALIDATION_ERROR"
    | "NETWORK_ERROR"
    | "SERVER_ERROR";
  message: string;
}

export type LoginResponse = LoginSuccessResponse | LoginErrorResponse;
