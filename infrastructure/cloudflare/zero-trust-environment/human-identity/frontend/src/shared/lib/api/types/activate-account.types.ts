export interface ActivateAccountRequest {
  token: string;
  password: string;
}

export interface ActivateAccountSuccessResponse {
  result: "SUCCESS";
  enrollmentProof: string;
  message: string;
}

export interface ActivateAccountErrorResponse {
  result:
    | "TOKEN_EXPIRED"
    | "TOKEN_INVALID"
    | "VALIDATION_ERROR"
    | "NETWORK_ERROR"
    | "SERVER_ERROR";
  message: string;
}

export type ActivateAccountResponse =
  | ActivateAccountSuccessResponse
  | ActivateAccountErrorResponse;
