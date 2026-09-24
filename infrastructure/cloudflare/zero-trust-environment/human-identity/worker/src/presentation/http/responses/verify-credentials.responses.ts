import type { CredentialVerificationResult, StandardHttpResponse } from '@/application/auth/auth.types';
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

export function VerifyCredentialsToHttpResponse(result: CredentialVerificationResult): StandardHttpResponse {
	if (result.kind === 'MFA_REQUIRED') {
		return {
			status: 200,
			body: {
				result: 'MFA_REQUIRED',
				mfaPendingProof: result.mfaPendingProof,
			},
		};
	}

	if (result.kind === 'ACCOUNT_LOCKED') {
		return {
			status: 403,
			body: {
				result: 'ACCOUNT_LOCKED',
				message: AUTH_MESSAGES.accountLocked,
			},
		};
	}

	if (result.kind === 'ACCOUNT_INACTIVE') {
		return {
			status: 403,
			body: {
				result: 'ACCOUNT_INACTIVE',
				message: AUTH_MESSAGES.accountInactive,
			},
		};
	}

	if (result.kind === 'UNAVAILABLE') {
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
