import type { PendingProofCheck } from '../../../application/mfa-pending/pending-proof.types';
import { api } from '../internal-api';
import { mapBackendValidatePendingProofResponse } from '../pending-proof.mapping';

/** Asks Identity whether a pending proof is real and unused. The worker never checks a proof itself. */
export async function requestValidatePendingProof(proof: string): Promise<PendingProofCheck> {
	if (!proof) {
		return { kind: 'invalid' };
	}

	try {
		const response = await api.mfa.validatePendingProof({ mfaPendingProof: proof });
		return mapBackendValidatePendingProofResponse(response.status, response.body);
	} catch (error) {
		console.error('validate-pending-proof fetch failed', error);
		return { kind: 'unavailable' };
	}
}
