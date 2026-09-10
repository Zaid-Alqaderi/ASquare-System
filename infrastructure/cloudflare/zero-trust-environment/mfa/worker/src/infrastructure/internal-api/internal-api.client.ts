import { getRequestUrl } from './internal-api.helpers';
import { parseJsonSafely } from '../../shared/utils/safe-json';

export interface JsonPostResult {
	status: number;
	body: unknown;
}

export async function SendPostJsonRequest(route: string, body: unknown): Promise<JsonPostResult> {
	const url = getRequestUrl(route);
	const workerSecretKey = process.env.WORKER_SECRET_KEY;
	if (!workerSecretKey) {
		throw new Error('WORKER_SECRET_KEY is not set');
	}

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
