import type { AuthHttpResponse, CredentialVerificationResult } from '@/application/auth/auth.types';
import { AUTH_MESSAGES } from '@/config/auth.messages';

export function validationErrorResponse() {
	return {
		status: 400,
		body: {
			result: 'VALIDATION_ERROR',
			message: AUTH_MESSAGES.invalidRequest,
		},
	};
}

export function toAuthHttpResponse(result: CredentialVerificationResult): AuthHttpResponse {
	if (result === 'VALID') {
		return {
			status: 200,
			body: {
				result: 'SUCCESS',
				message: '',
			},
		};
	}

	if (result === 'ACCOUNT_LOCKED') {
		return {
			status: 403,
			body: {
				result: 'ACCOUNT_LOCKED',
				message: AUTH_MESSAGES.accountLocked,
			},
		};
	}

	if (result === 'ACCOUNT_INACTIVE') {
		return {
			status: 403,
			body: {
				result: 'ACCOUNT_INACTIVE',
				message: AUTH_MESSAGES.accountInactive,
			},
		};
	}

	if (result === 'UNAVAILABLE') {
		return {
			status: 500,
			body: {
				result: 'SERVER_ERROR',
				message: AUTH_MESSAGES.serverError,
			},
		};
	}

	return {
		status: 401,
		body: {
			result: 'INVALID_CREDENTIALS',
			message: AUTH_MESSAGES.invalidCredentials,
		},
	};
}
