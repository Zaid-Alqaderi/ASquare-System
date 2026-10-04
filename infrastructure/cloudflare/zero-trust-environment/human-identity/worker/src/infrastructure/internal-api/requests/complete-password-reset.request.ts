import { api } from '../internal-api';
import { mapBackendCompletePasswordResetResponse } from '../password-reset.mapping';
import type { CompletePasswordResetResult } from '@/application/password-reset/password-reset.types';

export async function requestCompletePasswordReset(
	passwordResetProof: string,
	newPassword: string,
): Promise<CompletePasswordResetResult> {
	try {
		const response = await api.auth.completePasswordReset({ passwordResetProof, newPassword });
		return mapBackendCompletePasswordResetResponse(response.status, response.body);
	} catch {
		return { kind: 'UNAVAILABLE' };
	}
}
