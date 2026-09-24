import { INTERNAL_API_CONFIG } from './internal-api.config';

function getBackendBaseUrl(): string {
	const baseUrl = INTERNAL_API_CONFIG.BASE_URL;

	if (!baseUrl) {
		throw new Error('Backend base URL is not configured.');
	}

	let parsed: URL;

	try {
		parsed = new URL(baseUrl);
	} catch {
		throw new Error('Backend base URL is invalid.');
	}

	if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
		throw new Error('Backend base URL is invalid.');
	}

	if (parsed.username || parsed.password) {
		throw new Error('Backend base URL is invalid.');
	}

	return `${parsed.protocol}//${parsed.host}`;
}

export function getRequestUrl(route: string): URL {
	return new URL(route, getBackendBaseUrl());
}
