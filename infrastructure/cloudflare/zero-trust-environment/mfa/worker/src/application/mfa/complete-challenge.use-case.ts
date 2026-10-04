import type { CompleteChallengeInput, CompleteChallengeResult } from './mfa.types';
import { requestCompleteChallenge } from '../../infrastructure/internal-api/requests/complete-challenge.request';

/**
 * The worker does not judge the proof. Identity checks it (exists, unexpired, unused) as part of completing the
 * challenge and consumes it on success, so a single call decides both the proof and the code.
 */
export async function completeChallenge(input: CompleteChallengeInput): Promise<CompleteChallengeResult> {
	if (!input.proof) {
		return { kind: 'PENDING_MISSING' };
	}

	return requestCompleteChallenge({
		proof: input.proof,
		code: input.code,
	});
}
