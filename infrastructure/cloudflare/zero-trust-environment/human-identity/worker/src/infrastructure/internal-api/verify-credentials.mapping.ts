import type { CredentialVerificationResult } from '@/application/auth/auth.types';
import { IDENTITY_PROBLEM_TITLES } from './internal-api.config';

const ACCOUNT_INACTIVE_TITLES = new Set<string>([
	IDENTITY_PROBLEM_TITLES.PENDING,
	IDENTITY_PROBLEM_TITLES.SUSPENDED,
	IDENTITY_PROBLEM_TITLES.DISABLED,
	IDENTITY_PROBLEM_TITLES.OFFBOARDED,
]);

export function mapBackendVerifyCredentialsResponse(
	status: number,
	payload: unknown,
): CredentialVerificationResult {
	if (status >= 500) {
		return { kind: 'UNAVAILABLE' };
	}

	const title = readProblemTitle(payload);

	if (title === IDENTITY_PROBLEM_TITLES.LOCKED) {
		return { kind: 'ACCOUNT_LOCKED' };
	}

	if (title !== undefined && ACCOUNT_INACTIVE_TITLES.has(title)) {
		return { kind: 'ACCOUNT_INACTIVE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED) {
		return { kind: 'UNAVAILABLE' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.INVALID_CREDENTIALS) {
		return { kind: 'INVALID_CREDENTIALS' };
	}

	if (status >= 200 && status < 300) {
		const proof = readMfaPendingProof(payload);
		if (proof === undefined) {
			return { kind: 'UNAVAILABLE' };
		}

		return { kind: 'MFA_REQUIRED', mfaPendingProof: proof };
	}

	if (status >= 400) {
		return { kind: 'INVALID_CREDENTIALS' };
	}

	return { kind: 'UNAVAILABLE' };
}

function readMfaPendingProof(payload: unknown): string | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const proof = (payload as { mfaPendingProof?: unknown }).mfaPendingProof;
	if (typeof proof !== 'string') {
		return undefined;
	}

	const trimmed = proof.trim();
	return trimmed.length > 0 ? trimmed : undefined;
}

function readProblemTitle(payload: unknown): string | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const title = (payload as { title?: unknown }).title;
	return typeof title === 'string' && title.length > 0 ? title : undefined;
}
