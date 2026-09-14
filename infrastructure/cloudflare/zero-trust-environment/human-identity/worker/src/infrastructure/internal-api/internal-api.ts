import { SendPostJsonRequest } from './internal-api.client';
import { INTERNAL_API_CONFIG } from './internal-api.config';
import type {
	CompleteActivationRequest,
	CompletePasswordResetRequest,
	ForgotPasswordRequest,
	ValidateActivationRequest,
	ValidatePasswordResetRequest,
	VerifyCredentialsRequest,
} from './internal-api.types';

export const api = {
	auth: {
		verifyCredentials: (body: VerifyCredentialsRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.VERIFY_CREDENTIALS, body),
		forgotPassword: (body: ForgotPasswordRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.FORGOT_PASSWORD, body),
		validatePasswordReset: (body: ValidatePasswordResetRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.VALIDATE_PASSWORD_RESET, body),
		completePasswordReset: (body: CompletePasswordResetRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.COMPLETE_PASSWORD_RESET, body),
	},
	activation: {
		validate: (body: ValidateActivationRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.VALIDATE_ACTIVATION, body),
		complete: (body: CompleteActivationRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.COMPLETE_ACTIVATION, body),
	},
} as const;
