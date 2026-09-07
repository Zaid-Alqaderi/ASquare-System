import type { CredentialVerificationResult, LoginCredentials } from './auth.types';
import { requestCredentialVerification } from '../../infrastructure/identity-api/verify-credentials.request';

export async function verifyCredentials(credentials: LoginCredentials): Promise<CredentialVerificationResult> {
	return requestCredentialVerification(credentials);
}
