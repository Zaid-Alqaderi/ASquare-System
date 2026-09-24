import { api } from '../internal-api';
import { mapBackendValidatePasswordResetResponse } from '../password-reset.mapping';
import type { ValidatePasswordResetResult } from '@/application/password-reset/password-reset.types';

export async function requestValidatePasswordReset(token: string): Promise<ValidatePasswordResetResult> {
	try {
		const response = await api.auth.validatePasswordReset({ token });
		return mapBackendValidatePasswordResetResponse(response.status, response.body);
	} catch {
		return { kind: 'UNAVAILABLE' };
	}
}
