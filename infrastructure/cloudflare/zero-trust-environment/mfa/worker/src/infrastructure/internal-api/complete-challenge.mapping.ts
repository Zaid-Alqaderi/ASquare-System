import type { CompleteChallengeResult } from '../../application/mfa/mfa.types';
import { IDENTITY_PROBLEM_TITLES } from './internal-api.config';

export function mapBackendCompleteChallengeResponse(
	status: number,
	payload: unknown,
): CompleteChallengeResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	const title = readProblemTitle(payload);
	const detail = readProblemDetail(payload);

	if (title === IDENTITY_PROBLEM_TITLES.MFA_FAILED) {
		return { kind: 'INVALID_CODE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.EXPIRED) {
		return { kind: 'EXPIRED' };
	}

	if (isWorkerAuthFailure(title, detail)) {
		return { kind: 'WORKER_AUTH_FAILED' };
	}

	if (
		title === IDENTITY_PROBLEM_TITLES.INVALID_REQUEST ||
		title === IDENTITY_PROBLEM_TITLES.INVALID_CREDENTIALS ||
		title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED ||
		title === IDENTITY_PROBLEM_TITLES.PENDING ||
		title === IDENTITY_PROBLEM_TITLES.LOCKED ||
		title === IDENTITY_PROBLEM_TITLES.SUSPENDED ||
		title === IDENTITY_PROBLEM_TITLES.DISABLED ||
		title === IDENTITY_PROBLEM_TITLES.OFFBOARDED ||
		title === IDENTITY_PROBLEM_TITLES.REVOKED
	) {
		return { kind: 'INVALID_PROOF' };
	}

	if (status >= 200 && status < 300) {
		const tokens = readSessionTokens(payload);
		if (!tokens) {
			return { kind: 'UNAVAILABLE' };
		}

		return { kind: 'SIGNED_IN', ...tokens };
	}

	if (status >= 400) {
		return { kind: 'INVALID_PROOF' };
	}

	return { kind: 'UNAVAILABLE' };
}

export function isWorkerAuthFailure(title: string | undefined, detail: string | undefined): boolean {
	if (title === IDENTITY_PROBLEM_TITLES.FORBIDDEN) {
		return true;
	}

	if (title !== IDENTITY_PROBLEM_TITLES.UNAUTHORIZED || !detail) {
		return false;
	}

	return (
		detail === 'Worker authentication is required.' ||
		detail === 'This worker is not authorized for this operation.'
	);
}

function readSessionTokens(payload: unknown): { accessToken: string; refreshToken: string } | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const record = payload as { accessToken?: unknown; refreshToken?: unknown; employeeId?: unknown };
	if (typeof record.employeeId === 'string' && record.employeeId.length > 0) {
		return undefined;
	}

	if (typeof record.accessToken !== 'string' || record.accessToken.length === 0) {
		return undefined;
	}

	if (typeof record.refreshToken !== 'string' || record.refreshToken.length === 0) {
		return undefined;
	}

	return {
		accessToken: record.accessToken,
		refreshToken: record.refreshToken,
	};
}

function readProblemTitle(payload: unknown): string | undefined {
	return readStringField(payload, 'title');
}

function readProblemDetail(payload: unknown): string | undefined {
	return readStringField(payload, 'detail');
}

function readStringField(payload: unknown, field: string): string | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const value = (payload as Record<string, unknown>)[field];
	return typeof value === 'string' && value.length > 0 ? value : undefined;
}
