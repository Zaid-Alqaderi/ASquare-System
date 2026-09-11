import type {
	CompleteEnrollmentResult,
	SetupEnrollmentResult,
	ValidateEnrollmentResult,
} from '../../application/enrollment/enrollment.types';
import { IDENTITY_PROBLEM_TITLES } from './internal-api.config';

export function mapBackendValidateEnrollmentResponse(
	status: number,
	payload: unknown,
): ValidateEnrollmentResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	const title = readProblemTitle(payload);
	if (title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED) {
		return { kind: 'UNAVAILABLE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.INVALID_ENROLLMENT || status >= 400) {
		return { kind: 'INVALID_ENROLLMENT' };
	}

	if (status >= 200 && status < 300) {
		const enrollmentProof = readNonEmptyString(payload, 'enrollmentProof');
		if (enrollmentProof === undefined) {
			return { kind: 'UNAVAILABLE' };
		}

		return { kind: 'ENROLLMENT_VALID', enrollmentProof };
	}

	return { kind: 'UNAVAILABLE' };
}

export function mapBackendSetupEnrollmentResponse(
	status: number,
	payload: unknown,
): SetupEnrollmentResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	const title = readProblemTitle(payload);
	if (title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED) {
		return { kind: 'UNAVAILABLE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.INVALID_ENROLLMENT || status >= 400) {
		return { kind: 'INVALID_PROOF' };
	}

	if (status >= 200 && status < 300) {
		const enrollmentId = readNonEmptyString(payload, 'enrollmentId');
		const sharedSecret = readNonEmptyString(payload, 'sharedSecret');
		const challengeId = readNonEmptyString(payload, 'challengeId');
		const otpauthUrl = readNonEmptyString(payload, 'otpauthUrl');
		if (
			enrollmentId === undefined ||
			sharedSecret === undefined ||
			challengeId === undefined ||
			otpauthUrl === undefined
		) {
			return { kind: 'UNAVAILABLE' };
		}

		return {
			kind: 'READY',
			enrollmentId,
			sharedSecret,
			challengeId,
			otpauthUrl,
		};
	}

	return { kind: 'UNAVAILABLE' };
}

export function mapBackendCompleteEnrollmentResponse(
	status: number,
	payload: unknown,
): CompleteEnrollmentResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	const title = readProblemTitle(payload);
	if (title === IDENTITY_PROBLEM_TITLES.MFA_FAILED) {
		return { kind: 'INVALID_CODE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED) {
		return { kind: 'UNAVAILABLE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.INVALID_ENROLLMENT || status >= 400) {
		return { kind: 'INVALID_PROOF' };
	}

	if (status >= 200 && status < 300) {
		const recoveryCodes = readRecoveryCodes(payload);
		if (recoveryCodes === undefined) {
			return { kind: 'UNAVAILABLE' };
		}

		return { kind: 'CONFIRMED', recoveryCodes };
	}

	return { kind: 'UNAVAILABLE' };
}

function readRecoveryCodes(payload: unknown): string[] | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const value = (payload as { recoveryCodes?: unknown }).recoveryCodes;
	if (!Array.isArray(value) || value.length !== 8) {
		return undefined;
	}

	const codes = value.map((code) => (typeof code === 'string' ? code.trim() : ''));
	if (codes.some((code) => code.length === 0)) {
		return undefined;
	}

	return codes;
}

function readNonEmptyString(payload: unknown, field: string): string | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const value = (payload as Record<string, unknown>)[field];
	if (typeof value !== 'string') {
		return undefined;
	}

	const trimmed = value.trim();
	return trimmed.length > 0 ? trimmed : undefined;
}

function readProblemTitle(payload: unknown): string | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const title = (payload as { title?: unknown }).title;
	return typeof title === 'string' && title.length > 0 ? title : undefined;
}
