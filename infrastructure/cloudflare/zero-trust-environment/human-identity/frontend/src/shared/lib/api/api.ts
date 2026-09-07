import { API_PATHS } from "./api.config";
import { mutate } from "./mutation";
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
import type { RequestOptions } from "./types/request.types";
import type {
  ResetPasswordRequest,
  ResetPasswordResponse,
} from "./types/reset-password.types";

export const api = {
  auth: {
    login: (body: LoginRequest, options: RequestOptions = {}) =>
      mutate<LoginRequest, LoginResponse>({
        path: API_PATHS.login,
        body,
        parse: parseLoginResponse,
        ...options,
      }),
    forgotPassword: (
      body: ForgotPasswordRequest,
      options: RequestOptions = {},
    ) =>
      mutate<ForgotPasswordRequest, ForgotPasswordResponse>({
        path: API_PATHS.forgotPassword,
        body,
        parse: parseForgotPasswordResponse,
        ...options,
      }),
    resetPassword: (body: ResetPasswordRequest, options: RequestOptions = {}) =>
      mutate<ResetPasswordRequest, ResetPasswordResponse>({
        path: API_PATHS.resetPassword,
        body,
        parse: parseResetPasswordResponse,
        ...options,
      }),
    activateAccount: (
      body: ActivateAccountRequest,
      options: RequestOptions = {},
    ) =>
      mutate<ActivateAccountRequest, ActivateAccountResponse>({
        path: API_PATHS.activateAccount,
        body,
        parse: parseActivateAccountResponse,
        ...options,
      }),
  },
} as const;
