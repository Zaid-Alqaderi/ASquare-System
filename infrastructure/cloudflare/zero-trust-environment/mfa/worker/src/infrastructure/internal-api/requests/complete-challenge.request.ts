import type { CompleteChallengeInput, CompleteChallengeResult } from '../../../application/mfa/mfa.types';
import { api } from '../internal-api';
import { mapBackendCompleteChallengeResponse } from '../complete-challenge.mapping';

export async function requestCompleteChallenge(
	input: CompleteChallengeInput,
): Promise<CompleteChallengeResult> {
	try {
		const response = await api.mfa.completeChallenge({
			mfaPendingProof: input.proof,
			code: input.code,
		});
		return mapBackendCompleteChallengeResponse(response.status, response.body);
	} catch (error) {
		console.error('complete-challenge fetch failed', error);
		return { kind: 'UNAVAILABLE' };
	}
}
