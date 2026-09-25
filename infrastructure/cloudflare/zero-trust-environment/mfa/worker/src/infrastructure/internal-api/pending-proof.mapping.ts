import type { PendingProofCheck } from '../../application/mfa-pending/pending-proof.types';
import { isWorkerAuthFailure } from './complete-challenge.mapping';
import { IDENTITY_PROBLEM_TITLES } from './internal-api.config';

export function mapBackendValidatePendingProofResponse(status: number, payload: unknown): PendingProofCheck {
	if (status >= 500) {
		return { kind: 'unavailable' };
	}

	const record = typeof payload === 'object' && payload !== null ? (payload as Record<string, unknown>) : {};
	const title = typeof record.title === 'string' ? record.title : undefined;
	const detail = typeof record.detail === 'string' ? record.detail : undefined;

	if (status >= 200 && status < 300) {
		const expiresAt = record.expiresAtUnixSeconds;
		return typeof expiresAt === 'number' && Number.isFinite(expiresAt)
			? { kind: 'valid', expiresAt }
			: { kind: 'unavailable' };
	}

	if (isWorkerAuthFailure(title, detail)) {
		return { kind: 'worker_auth_failed' };
	}

	if (title === IDENTITY_PROBLEM_TITLES.EXPIRED) {
		return { kind: 'expired' };
	}

	return { kind: 'invalid' };
}
