import type { CredentialVerificationResult, LoginCredentials } from '@/application/auth/auth.types';
import { api } from '../internal-api';
import { mapBackendVerifyCredentialsResponse } from '../verify-credentials.mapping';

export async function requestCredentialVerification(
	credentials: LoginCredentials,
): Promise<CredentialVerificationResult> {
	try {
		const response = await api.auth.verifyCredentials({
			email: credentials.email,
			password: credentials.password,
		});
		console.log('verify-credentials backend', response.status, response.body);
		return mapBackendVerifyCredentialsResponse(response.status, response.body);
	} catch (error) {
		console.error('verify-credentials fetch failed', error);
		return { kind: 'UNAVAILABLE' };
	}
}
