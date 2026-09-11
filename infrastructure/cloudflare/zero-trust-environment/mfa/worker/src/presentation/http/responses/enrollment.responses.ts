import type {
	CompleteEnrollmentResult,
	SetupEnrollmentResult,
	ValidateEnrollmentResult,
} from '../../../application/enrollment/enrollment.types';
import { MFA_MESSAGES } from '../../../config/mfa.messages';
import { validationErrorResponse } from './complete-challenge.responses';

export { validationErrorResponse };

export function ValidateEnrollmentToHttpResponse(result: ValidateEnrollmentResult) {
	if (result.kind === 'ENROLLMENT_VALID') {
		return {
			status: 200,
			body: {
				result: 'ENROLLMENT_VALID' as const,
			},
		};
	}

	if (result.kind === 'UNAVAILABLE') {
		return {
			status: 500,
			body: {
				result: 'SERVER_ERROR',
				message: MFA_MESSAGES.serverError,
			},
		};
	}

	return {
		status: 400,
		body: {
			result: 'INVALID_ENROLLMENT',
			message: MFA_MESSAGES.invalidEnrollment,
		},
	};
}

export function SetupEnrollmentToHttpResponse(result: SetupEnrollmentResult) {
	if (result.kind === 'READY') {
		return {
			status: 200,
			body: {
				result: 'READY' as const,
				enrollmentId: result.enrollmentId,
				sharedSecret: result.sharedSecret,
				challengeId: result.challengeId,
				otpauthUrl: result.otpauthUrl,
			},
		};
	}

	if (result.kind === 'UNAVAILABLE') {
		return {
			status: 500,
			body: {
				result: 'SERVER_ERROR',
				message: MFA_MESSAGES.serverError,
			},
		};
	}

	return {
		status: 401,
		body: {
			result: 'INVALID_PROOF',
			message: MFA_MESSAGES.invalidProof,
		},
	};
}

export function CompleteEnrollmentToHttpResponse(result: CompleteEnrollmentResult) {
	if (result.kind === 'CONFIRMED') {
		return {
			status: 200,
			body: {
				result: 'CONFIRMED' as const,
				recoveryCodes: result.recoveryCodes,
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

	if (result.kind === 'PROOF_MISSING') {
		return {
			status: 400,
			body: {
				result: 'ENROLLMENT_PROOF_MISSING',
				message: MFA_MESSAGES.invalidEnrollment,
			},
		};
	}

	if (result.kind === 'UNAVAILABLE') {
		return {
			status: 500,
			body: {
				result: 'SERVER_ERROR',
				message: MFA_MESSAGES.serverError,
			},
		};
	}

	return {
		status: 401,
		body: {
			result: 'INVALID_PROOF',
			message: MFA_MESSAGES.invalidProof,
		},
	};
}
