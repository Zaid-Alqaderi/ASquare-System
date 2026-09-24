import { IDENTITY_PROBLEM_TITLES } from './internal-api.config';
import type {
	CompletePasswordResetResult,
	ForgotPasswordResult,
	ValidatePasswordResetResult,
} from '@/application/password-reset/password-reset.types';

export function mapBackendForgotPasswordResponse(status: number): ForgotPasswordResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	if (status >= 200 && status < 300) {
		return { kind: 'SUCCESS' };
	}

	// Enumeration-safe: treat client errors as success at the Worker boundary.
	if (status >= 400 && status < 500) {
		return { kind: 'SUCCESS' };
	}

	return { kind: 'UNAVAILABLE' };
}

export function mapBackendValidatePasswordResetResponse(
	status: number,
	payload: unknown,
): ValidatePasswordResetResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	const title = readProblemTitle(payload);
	if (title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED) {
		return { kind: 'UNAVAILABLE' };
	}

	if (
		title === IDENTITY_PROBLEM_TITLES.INVALID_PASSWORD_RESET ||
		title === IDENTITY_PROBLEM_TITLES.EXPIRED ||
		status >= 400
	) {
		return { kind: 'INVALID_PASSWORD_RESET' };
	}

	if (status >= 200 && status < 300) {
		const passwordResetProof = readNonEmptyString(payload, 'passwordResetProof');
		if (passwordResetProof === undefined) {
			return { kind: 'UNAVAILABLE' };
		}

		return { kind: 'PASSWORD_RESET_VALID', passwordResetProof };
	}

	return { kind: 'UNAVAILABLE' };
}

export function mapBackendCompletePasswordResetResponse(
	status: number,
	payload: unknown,
): CompletePasswordResetResult {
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

	if (
		title === IDENTITY_PROBLEM_TITLES.INVALID_PASSWORD_RESET ||
		title === IDENTITY_PROBLEM_TITLES.EXPIRED ||
		status >= 400
	) {
		return { kind: 'INVALID_PASSWORD_RESET' };
	}

	if (status >= 200 && status < 300) {
		return { kind: 'SUCCESS' };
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
