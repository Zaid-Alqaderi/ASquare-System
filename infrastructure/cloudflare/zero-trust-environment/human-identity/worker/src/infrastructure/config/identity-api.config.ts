export function getIdentityApiBaseUrl(): string {
	const configured = process.env.IDENTITY_BACKEND_BASE_URL?.trim();

	if (!configured) {
		throw new Error('Identity API base URL is not configured.');
	}

	let parsed: URL;

	try {
		parsed = new URL(configured);
	} catch {
		throw new Error('Identity API base URL is invalid.');
	}

	if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
		throw new Error('Identity API base URL is invalid.');
	}

	if (parsed.username || parsed.password) {
		throw new Error('Identity API base URL is invalid.');
	}

	return `${parsed.protocol}//${parsed.host}`;
}
