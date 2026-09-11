import type { CompleteActivationResult, ValidateActivationResult } from '@/application/activation/activation.types';
import { AUTH_MESSAGES } from '@/config/auth.messages';
import { validationErrorResponse } from './verify-credentials.responses';

export { validationErrorResponse };

export function ValidateActivationToHttpResponse(result: ValidateActivationResult) {
	if (result.kind === 'ACTIVATION_VALID') {
		return {
			status: 200,
			body: {
				result: 'ACTIVATION_VALID',
				email: result.email,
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
		status: 400,
		body: {
			result: 'INVALID_ACTIVATION',
			message: AUTH_MESSAGES.invalidActivation,
		},
	};
}

export function CompleteActivationToHttpResponse(result: CompleteActivationResult) {
	if (result.kind === 'MFA_ENROLLMENT_REQUIRED') {
		return {
			status: 200,
			body: {
				result: 'MFA_ENROLLMENT_REQUIRED',
				mfaEnrollmentToken: result.mfaEnrollmentToken,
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

	if (result.kind === 'PROOF_MISSING') {
		return {
			status: 400,
			body: {
				result: 'ACTIVATION_PROOF_MISSING',
				message: AUTH_MESSAGES.invalidActivation,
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
		status: 400,
		body: {
			result: 'INVALID_ACTIVATION',
			message: AUTH_MESSAGES.invalidActivation,
		},
	};
}
