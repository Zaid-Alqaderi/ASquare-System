import type {
	CompleteActivationResult,
	ValidateActivationResult,
} from '@/application/activation/activation.types';
import { IDENTITY_PROBLEM_TITLES } from './internal-api.config';

export function mapBackendValidateActivationResponse(
	status: number,
	payload: unknown,
): ValidateActivationResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	const title = readProblemTitle(payload);
	if (title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED) {
		return { kind: 'UNAVAILABLE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.INVALID_ACTIVATION || status >= 400) {
		return { kind: 'INVALID_ACTIVATION' };
	}

	if (status >= 200 && status < 300) {
		const email = readNonEmptyString(payload, 'email');
		const activationProof = readNonEmptyString(payload, 'activationProof');
		if (email === undefined || activationProof === undefined) {
			return { kind: 'UNAVAILABLE' };
		}

		return { kind: 'ACTIVATION_VALID', email, activationProof };
	}

	return { kind: 'UNAVAILABLE' };
}

export function mapBackendCompleteActivationResponse(
	status: number,
	payload: unknown,
): CompleteActivationResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	const title = readProblemTitle(payload);
	if (title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED) {
		return { kind: 'UNAVAILABLE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.INVALID_REQUEST) {
		return { kind: 'PASSWORD_INVALID' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.INVALID_ACTIVATION || status >= 400) {
		return { kind: 'INVALID_ACTIVATION' };
	}

	if (status >= 200 && status < 300) {
		if (
			typeof payload === 'object' &&
			payload !== null &&
			('mfaEnrollmentProof' in payload || 'enrollmentProof' in payload)
		) {
			return { kind: 'UNAVAILABLE' };
		}

		const mfaEnrollmentToken = readNonEmptyString(payload, 'mfaEnrollmentToken');
		if (mfaEnrollmentToken === undefined) {
			return { kind: 'UNAVAILABLE' };
		}

		return { kind: 'MFA_ENROLLMENT_REQUIRED', mfaEnrollmentToken };
	}

	return { kind: 'UNAVAILABLE' };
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
