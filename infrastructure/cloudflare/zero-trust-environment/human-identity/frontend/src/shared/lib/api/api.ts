import { API_PATHS } from "./api.config";
import { createJsonMutation } from "./mutation";
import { parseActivateAccountResponse } from "./parsers/activate-account.parse";
import { parseForgotPasswordResponse } from "./parsers/forgot-password.parse";
import { parseLoginResponse } from "./parsers/login.parse";
import { parseResetPasswordResponse } from "./parsers/reset-password.parse";
import type {
  ActivateAccountRequest,
  ActivateAccountResponse,
} from "./types/activate-account.types";
import type {
  ForgotPasswordRequest,
  ForgotPasswordResponse,
} from "./types/forgot-password.types";
import type { LoginRequest, LoginResponse } from "./types/login.types";
import type {
  ResetPasswordRequest,
  ResetPasswordResponse,
} from "./types/reset-password.types";

export const api = {
  auth: {
    login: createJsonMutation<LoginRequest, LoginResponse>({
      path: API_PATHS.login,
      parse: parseLoginResponse,
    }),
    forgotPassword: createJsonMutation<
      ForgotPasswordRequest,
      ForgotPasswordResponse
    >({
      path: API_PATHS.forgotPassword,
      parse: parseForgotPasswordResponse,
    }),
    resetPassword: createJsonMutation<
      ResetPasswordRequest,
      ResetPasswordResponse
    >({
      path: API_PATHS.resetPassword,
      parse: parseResetPasswordResponse,
    }),
    activateAccount: createJsonMutation<
      ActivateAccountRequest,
      ActivateAccountResponse
    >({
      path: API_PATHS.activateAccount,
      parse: parseActivateAccountResponse,
    }),
  },
} as const;
