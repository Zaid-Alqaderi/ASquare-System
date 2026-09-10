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

	if (title === IDENTITY_PROBLEM_TITLES.MFA_FAILED) {
		return { kind: 'INVALID_CODE' };
	}

	if (
		title === IDENTITY_PROBLEM_TITLES.INVALID_REQUEST ||
		title === IDENTITY_PROBLEM_TITLES.INVALID_CREDENTIALS ||
		title === IDENTITY_PROBLEM_TITLES.UNAUTHORIZED
	) {
		return { kind: 'INVALID_PROOF' };
	}

	if (status >= 200 && status < 300) {
		return { kind: 'SIGNED_IN' };
	}

	if (status === 401 || status === 403) {
		return { kind: 'INVALID_CODE' };
	}

	if (status >= 400) {
		return { kind: 'INVALID_PROOF' };
	}

	return { kind: 'UNAVAILABLE' };
}

function readProblemTitle(payload: unknown): string | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const title = (payload as { title?: unknown }).title;
	return typeof title === 'string' && title.length > 0 ? title : undefined;
}
