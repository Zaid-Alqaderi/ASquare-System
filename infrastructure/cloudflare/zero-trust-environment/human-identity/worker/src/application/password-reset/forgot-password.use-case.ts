import { requestForgotPassword } from '@/infrastructure/internal-api/requests/forgot-password.request';
import type { ForgotPasswordResult } from './password-reset.types';

export async function forgotPassword(email: string): Promise<ForgotPasswordResult> {
	return requestForgotPassword(email);
}
