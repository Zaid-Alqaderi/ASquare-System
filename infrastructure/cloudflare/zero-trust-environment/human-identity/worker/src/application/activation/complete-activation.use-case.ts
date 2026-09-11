import type { CompleteActivationResult } from './activation.types';
import { requestCompleteActivation } from '@/infrastructure/internal-api/requests/complete-activation.request';

export async function completeActivation(
	activationProof: string,
	password: string,
): Promise<CompleteActivationResult> {
	return requestCompleteActivation(activationProof, password);
}
