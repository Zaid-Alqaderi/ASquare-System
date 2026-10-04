export interface ForgotPasswordRequest {
  email: string;
}

export interface ForgotPasswordResponse {
  result: "SUCCESS";
  message: string;
}
