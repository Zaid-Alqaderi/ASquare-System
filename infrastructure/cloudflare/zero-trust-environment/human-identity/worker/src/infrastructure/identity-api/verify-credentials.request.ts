import type { CredentialVerificationResult, LoginCredentials } from '../../application/auth/auth.types';
import { SendPostJsonRequest } from './identity-api.client';
import type { VerifyCredentialsApiResponse } from './identity-api.types';

const VERIFY_CREDENTIALS_PATH = '/auth/verify-credentials';

const VERIFY_CREDENTIALS_API_RESULTS = [
	'VALID',
	'INVALID_CREDENTIALS',
	'ACCOUNT_LOCKED',
	'ACCOUNT_INACTIVE',
	'SUCCESS',
] as const satisfies readonly VerifyCredentialsApiResponse['result'][];

function readBackendResult(payload: unknown): VerifyCredentialsApiResponse['result'] | undefined {
	if (typeof payload !== 'object' || payload === null) {
		return undefined;
	}

	const result = (payload as { result?: unknown }).result;

	if (typeof result !== 'string' || !(VERIFY_CREDENTIALS_API_RESULTS as readonly string[]).includes(result)) {
		return undefined;
	}

	return result as VerifyCredentialsApiResponse['result'];
}

export async function requestCredentialVerification(credentials: LoginCredentials): Promise<CredentialVerificationResult> {
	let status: number;
	let payload: unknown;

	try {
		const response = await SendPostJsonRequest(VERIFY_CREDENTIALS_PATH, {
			email: credentials.email,
			password: credentials.password,
		});
		status = response.status;
		payload = response.body;
	} catch {
		return 'UNAVAILABLE';
	}

	const result = readBackendResult(payload);

	if (result === 'ACCOUNT_LOCKED') {
		return 'ACCOUNT_LOCKED';
	}

	if (result === 'ACCOUNT_INACTIVE') {
		return 'ACCOUNT_INACTIVE';
	}

	if (result === 'SUCCESS' || result === 'VALID') {
		return 'VALID';
	}

	if (status >= 200 && status < 300) {
		return 'VALID';
	}

	if (status >= 500) {
		return 'UNAVAILABLE';
	}

	return 'INVALID_CREDENTIALS';
}
