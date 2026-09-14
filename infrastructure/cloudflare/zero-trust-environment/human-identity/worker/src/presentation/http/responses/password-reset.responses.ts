import type {
	CompletePasswordResetResult,
	ForgotPasswordResult,
} from '@/application/password-reset/password-reset.types';
import { AUTH_MESSAGES } from '../../../config/auth.messages';

export function ForgotPasswordToHttpResponse(result: ForgotPasswordResult) {
	if (result.kind === 'SUCCESS') {
		return {
			status: 200,
			body: {
				result: 'SUCCESS',
				message: AUTH_MESSAGES.forgotPasswordSuccess,
			},
		};
	}

	return {
		status: 503,
		body: {
			result: 'SERVER_ERROR',
			message: AUTH_MESSAGES.serverError,
		},
	};
}

export function CompletePasswordResetToHttpResponse(result: CompletePasswordResetResult) {
	if (result.kind === 'SUCCESS') {
		return {
			status: 200,
			body: {
				result: 'SUCCESS',
				message: AUTH_MESSAGES.resetPasswordSuccess,
			},
		};
	}

	if (result.kind === 'PASSWORD_INVALID') {
		return {
			status: 400,
			body: {
				result: 'VALIDATION_ERROR',
				message: AUTH_MESSAGES.passwordInvalid,
			},
		};
	}

	if (result.kind === 'PROOF_MISSING' || result.kind === 'INVALID_PASSWORD_RESET') {
		return {
			status: 400,
			body: {
				result: 'TOKEN_INVALID',
				message: AUTH_MESSAGES.invalidPasswordReset,
			},
		};
	}

	return {
		status: 503,
		body: {
			result: 'SERVER_ERROR',
			message: AUTH_MESSAGES.serverError,
		},
	};
}

export function passwordResetValidationErrorResponse() {
	return {
		status: 400,
		body: {
			result: 'VALIDATION_ERROR',
			message: AUTH_MESSAGES.invalidRequest,
		},
	};
}
