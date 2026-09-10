import { SendPostJsonRequest } from './internal-api.client';
import { INTERNAL_API_CONFIG } from './internal-api.config';
import type { ForgotPasswordRequest, ResetPasswordRequest, VerifyCredentialsRequest } from './internal-api.types';

export const api = {
	auth: {
		verifyCredentials: (body: VerifyCredentialsRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.VERIFY_CREDENTIALS, body),
		forgotPassword: (body: ForgotPasswordRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.FORGOT_PASSWORD, body),
		resetPassword: (body: ResetPasswordRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.RESET_PASSWORD, body),
	},
} as const;
