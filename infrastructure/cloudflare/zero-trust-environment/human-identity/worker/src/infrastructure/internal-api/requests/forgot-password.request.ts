import { api } from '../internal-api';
import { mapBackendForgotPasswordResponse } from '../password-reset.mapping';
import type { ForgotPasswordResult } from '@/application/password-reset/password-reset.types';

export async function requestForgotPassword(email: string): Promise<ForgotPasswordResult> {
	try {
		const response = await api.auth.forgotPassword({ email });
		return mapBackendForgotPasswordResponse(response.status);
	} catch {
		return { kind: 'UNAVAILABLE' };
	}
}
