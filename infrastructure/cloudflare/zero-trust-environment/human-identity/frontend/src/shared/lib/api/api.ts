import { API_PATHS } from "./api.config";
import { mutate, query } from "./mutation";
import {
  parseCompleteActivationResponse,
  parseValidateActivationResponse,
} from "./parsers/activate-account.parse";
import { parseForgotPasswordResponse } from "./parsers/forgot-password.parse";
import { parseLoginResponse } from "./parsers/login.parse";
import { parseResetPasswordResponse } from "./parsers/reset-password.parse";
import { parseAuthSessionResponse } from "./parsers/session.parse";
import type {
  CompleteActivationRequest,
  CompleteActivationResponse,
  ValidateActivationRequest,
  ValidateActivationResponse,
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
import type { AuthSessionResponse } from "./types/session.types";

export const api = {
  auth: {
    login: (body: LoginRequest, options: RequestOptions = {}) =>
      mutate<LoginRequest, LoginResponse>({
        path: API_PATHS.login,
        body,
        parse: parseLoginResponse,
        ...options,
      }),
    session: (options: RequestOptions = {}) =>
      query<AuthSessionResponse>({
        path: API_PATHS.session,
        parse: parseAuthSessionResponse,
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
    validateActivation: (
      body: ValidateActivationRequest,
      options: RequestOptions = {},
    ) =>
      mutate<ValidateActivationRequest, ValidateActivationResponse>({
        path: API_PATHS.validateActivation,
        body,
        parse: parseValidateActivationResponse,
        sameOrigin: true,
        ...options,
      }),
    completeActivation: (
      body: CompleteActivationRequest,
      options: RequestOptions = {},
    ) =>
      mutate<CompleteActivationRequest, CompleteActivationResponse>({
        path: API_PATHS.completeActivation,
        body,
        parse: parseCompleteActivationResponse,
        sameOrigin: true,
        ...options,
      }),
  },
} as const;
