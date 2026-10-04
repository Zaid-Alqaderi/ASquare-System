import type { ValidateActivationResult } from './activation.types';
import { requestValidateActivation } from '@/infrastructure/internal-api/requests/validate-activation.request';

export async function validateActivation(token: string): Promise<ValidateActivationResult> {
	return requestValidateActivation(token);
}
