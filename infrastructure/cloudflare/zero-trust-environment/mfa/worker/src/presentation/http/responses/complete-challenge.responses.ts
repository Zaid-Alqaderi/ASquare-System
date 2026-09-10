import type { CompleteChallengeResult, StandardHttpResponse } from '../../../application/mfa/mfa.types';
import { MFA_MESSAGES } from '../../../config/mfa.messages';

export function validationErrorResponse() {
	return {
		status: 400,
		body: {
			result: 'VALIDATION_ERROR',
			message: MFA_MESSAGES.invalidRequest,
		},
	};
}

export function CompleteChallengeToHttpResponse(result: CompleteChallengeResult): StandardHttpResponse {
	if (result.kind === 'SIGNED_IN') {
		return {
			status: 200,
			body: {
				result: 'SIGNED_IN',
			},
		};
	}

	if (result.kind === 'INVALID_CODE') {
		return {
			status: 401,
			body: {
				result: 'INVALID_CODE',
				message: MFA_MESSAGES.invalidCode,
			},
		};
	}

	if (result.kind === 'INVALID_PROOF') {
		return {
			status: 401,
			body: {
				result: 'INVALID_PROOF',
				message: MFA_MESSAGES.invalidProof,
			},
		};
	}

	return {
		status: 500,
		body: {
			result: 'SERVER_ERROR',
			message: MFA_MESSAGES.serverError,
		},
	};
}
