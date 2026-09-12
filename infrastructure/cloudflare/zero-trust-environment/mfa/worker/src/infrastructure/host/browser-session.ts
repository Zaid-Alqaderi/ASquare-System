import { readCookie } from '../http/cookies';

export const IDENTITY_ACCESS_COOKIE = 'identity_access';
const ME_PATH = '/api/v1/me';

export async function hasValidIdentityAccess(cookieHeader: string | undefined): Promise<boolean> {
	const accessToken = readCookie(cookieHeader, IDENTITY_ACCESS_COOKIE);
	if (!accessToken) {
		return false;
	}

	const url = getMeUrl();
	if (!url) {
		return false;
	}

	try {
		const response = await fetch(url, {
			method: 'GET',
			headers: {
				Accept: 'application/json',
				Cookie: `${IDENTITY_ACCESS_COOKIE}=${encodeURIComponent(accessToken)}`,
			},
		});
		return response.status === 200;
	} catch {
		return false;
	}
}

function getMeUrl(): URL | undefined {
	const baseUrl = process.env.BACKEND_BASE_URL?.trim();
	if (!baseUrl) {
		return undefined;
	}

	try {
		return new URL(ME_PATH, baseUrl.endsWith('/') ? baseUrl : `${baseUrl}/`);
	} catch {
		return undefined;
	}
}
