import { INTERNAL_API_CONFIG } from './internal-api.config';
import { getRequestUrl } from './internal-api.helpers';
import { getWorkerSecret } from './worker-secret';
import { parseJsonSafely } from '../../shared/utils/safe-json';

export interface JsonPostResult {
	status: number;
	body: unknown;
}

export async function sendMachineClientAuthenticateRequest(clientId: string, clientSecret: string): Promise<JsonPostResult> {
	const url = getRequestUrl(INTERNAL_API_CONFIG.ROUTES.AUTHENTICATE_MACHINE_CLIENT);
	const workerSecretKey = getWorkerSecret();
	const response = await fetch(url, {
		method: 'POST',
		headers: {
			Accept: 'application/json',
			Authorization: `Bearer ${workerSecretKey}`,
			'X-Client-Id': clientId,
			'X-Client-Secret': clientSecret,
		},
	});

	return {
		status: response.status,
		body: await parseJsonSafely(response),
	};
}
