import type { ValidateActivationResult } from '@/application/activation/activation.types';
import { api } from '../internal-api';
import { mapBackendValidateActivationResponse } from '../activation.mapping';

export async function requestValidateActivation(token: string): Promise<ValidateActivationResult> {
	try {
		const response = await api.activation.validate({ token });
		return mapBackendValidateActivationResponse(response.status, response.body);
	} catch {
		return { kind: 'UNAVAILABLE' };
	}
}
