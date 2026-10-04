import { MFA_PENDING_PROOF } from '../../infrastructure/config/env';
import { requestValidatePendingProof } from '../../infrastructure/internal-api/requests/validate-pending-proof.request';
import type { PendingProofCheck } from './pending-proof.types';

export type CheckedPendingProof =
	| { kind: 'valid'; token: string; maxAgeSeconds: number }
	| Exclude<PendingProofCheck, { kind: 'valid' }>;

/** Live check against Identity. The cookie lifetime is capped by the backend-reported expiry. */
export async function checkPendingProof(
	token: string,
	now = Math.floor(Date.now() / 1000),
): Promise<CheckedPendingProof> {
	const result = await requestValidatePendingProof(token);
	if (result.kind !== 'valid') {
		return result;
	}

	const remainingSeconds = Math.floor(result.expiresAt) - now;
	if (remainingSeconds <= 0) {
		return { kind: 'expired' };
	}

	return {
		kind: 'valid',
		token,
		maxAgeSeconds: Math.min(remainingSeconds, MFA_PENDING_PROOF.MAX_COOKIE_AGE_SECONDS),
	};
}
