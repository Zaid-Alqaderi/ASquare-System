import type { CompleteActivationResult } from '@/application/activation/activation.types';
import { api } from '../internal-api';
import { mapBackendCompleteActivationResponse } from '../activation.mapping';

export async function requestCompleteActivation(
	activationProof: string,
	password: string,
): Promise<CompleteActivationResult> {
	try {
		const response = await api.activation.complete({ activationProof, password });
		return mapBackendCompleteActivationResponse(response.status, response.body);
	} catch {
		return { kind: 'UNAVAILABLE' };
	}
}
