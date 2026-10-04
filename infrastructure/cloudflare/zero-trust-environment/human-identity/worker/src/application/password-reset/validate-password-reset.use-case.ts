import { requestValidatePasswordReset } from '@/infrastructure/internal-api/requests/validate-password-reset.request';
import type { ValidatePasswordResetResult } from './password-reset.types';

export async function validatePasswordReset(token: string): Promise<ValidatePasswordResetResult> {
	return requestValidatePasswordReset(token);
}
