import { getIdentityApiBaseUrl } from '../config/identity-api.config';
import { parseJsonSafely } from '../../shared/utils/safe-json';

export interface JsonPostResult {
	status: number;
	body: unknown;
}

export async function SendPostJsonRequest(path: string, body: unknown): Promise<JsonPostResult> {
	const url = new URL(path, `${getIdentityApiBaseUrl()}/`);
	const response = await fetch(url, {
		method: 'POST',
		headers: {
			Accept: 'application/json',
			'Content-Type': 'application/json',
		},
		body: JSON.stringify(body),
	});

	return {
		status: response.status,
		body: await parseJsonSafely(response),
	};
}
