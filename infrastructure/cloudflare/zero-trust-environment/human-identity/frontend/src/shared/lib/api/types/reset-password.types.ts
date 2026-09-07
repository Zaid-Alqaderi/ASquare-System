export interface ResetPasswordRequest {
  token: string;
  newPassword: string;
}

export interface ResetPasswordSuccessResponse {
  result: "SUCCESS";
  message: string;
}

export interface ResetPasswordErrorResponse {
  result:
    | "TOKEN_EXPIRED"
    | "TOKEN_INVALID"
    | "VALIDATION_ERROR"
    | "NETWORK_ERROR"
    | "SERVER_ERROR";
  message: string;
}

export type ResetPasswordResponse =
  | ResetPasswordSuccessResponse
  | ResetPasswordErrorResponse;
