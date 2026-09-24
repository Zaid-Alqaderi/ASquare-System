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
				result: 'SIGNED_IN' as const,
				accessToken: result.accessToken,
				refreshToken: result.refreshToken,
			},
		};
	}

	const statusByKind: Record<Exclude<CompleteChallengeResult['kind'], 'SIGNED_IN'>, number> = {
		INVALID_CODE: 401,
		INVALID_PROOF: 401,
		PENDING_MISSING: 401,
		EXPIRED: 410,
		WORKER_AUTH_FAILED: 502,
		UNAVAILABLE: 503,
	};

	const messageByKind: Record<Exclude<CompleteChallengeResult['kind'], 'SIGNED_IN'>, string> = {
		INVALID_CODE: MFA_MESSAGES.invalidCode,
		INVALID_PROOF: MFA_MESSAGES.invalidProof,
		PENDING_MISSING: MFA_MESSAGES.pendingMissing,
		EXPIRED: MFA_MESSAGES.expired,
		WORKER_AUTH_FAILED: MFA_MESSAGES.workerAuthFailed,
		UNAVAILABLE: MFA_MESSAGES.unavailable,
	};

	return {
		status: statusByKind[result.kind],
		body: {
			result: result.kind,
			message: messageByKind[result.kind],
		},
	};
}
