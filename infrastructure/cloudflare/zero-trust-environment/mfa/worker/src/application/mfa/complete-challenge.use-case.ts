import type { CompleteChallengeInput, CompleteChallengeResult } from './mfa.types';
import { requestCompleteChallenge } from '../../infrastructure/internal-api/requests/complete-challenge.request';
import { verifyMfaPendingProof } from '../../infrastructure/security/mfa-pending-proof.verifier';

export async function completeChallenge(input: CompleteChallengeInput): Promise<CompleteChallengeResult> {
	const verified = await verifyMfaPendingProof(input.proof);
	if (!verified) {
		return { kind: 'INVALID_PROOF' };
	}

	return requestCompleteChallenge({
		proof: verified.token,
		code: input.code,
	});
}
