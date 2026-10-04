import { getRequestUrl } from './internal-api.helpers';
import { getWorkerSecret } from './worker-secret';
import { parseJsonSafely } from '../../shared/utils/safe-json';

export interface JsonPostResult {
	status: number;
	body: unknown;
}

export async function SendPostJsonRequest(route: string, body: unknown): Promise<JsonPostResult> {
	const url = getRequestUrl(route);
	const workerSecretKey = getWorkerSecret();

	const response = await fetch(url, {
		method: 'POST',
		headers: {
			Accept: 'application/json',
			'Content-Type': 'application/json',
			Authorization: `Bearer ${workerSecretKey}`,
		},
		body: JSON.stringify(body),
	});

	return {
		status: response.status,
		body: await parseJsonSafely(response),
	};
}
