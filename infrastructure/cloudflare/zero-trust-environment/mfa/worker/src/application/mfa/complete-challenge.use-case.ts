import type { CompleteChallengeInput, CompleteChallengeResult } from './mfa.types';
import { requestCompleteChallenge } from '../../infrastructure/internal-api/requests/complete-challenge.request';
import { inspectMfaPendingProof } from '../../infrastructure/security/mfa-pending-proof.verifier';

export async function completeChallenge(input: CompleteChallengeInput): Promise<CompleteChallengeResult> {
	if (!input.proof) {
		return { kind: 'PENDING_MISSING' };
	}

	const inspected = await inspectMfaPendingProof(input.proof);
	if (inspected.kind === 'expired') {
		return { kind: 'EXPIRED' };
	}

	if (inspected.kind !== 'valid') {
		return { kind: 'INVALID_PROOF' };
	}

	return requestCompleteChallenge({
		proof: inspected.token,
		code: input.code,
	});
}
