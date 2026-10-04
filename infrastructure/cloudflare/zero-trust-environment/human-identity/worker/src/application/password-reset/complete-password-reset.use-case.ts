import { requestCompletePasswordReset } from '@/infrastructure/internal-api/requests/complete-password-reset.request';
import type { CompletePasswordResetResult } from './password-reset.types';

export async function completePasswordReset(
	passwordResetProof: string,
	newPassword: string,
): Promise<CompletePasswordResetResult> {
	return requestCompletePasswordReset(passwordResetProof, newPassword);
}
