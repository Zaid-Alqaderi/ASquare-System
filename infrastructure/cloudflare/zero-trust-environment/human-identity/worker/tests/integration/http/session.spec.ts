import { SELF } from 'cloudflare:test';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

const MFA_CHALLENGE_URL = 'http://localhost:3001/challenge';
const ME_PATH = '/api/v1/me';

let meStatus = 401;
let capturedMeCookie: string | null = null;
const originalFetch = globalThis.fetch;

beforeEach(() => {
	meStatus = 401;
	capturedMeCookie = null;
	globalThis.fetch = async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
		const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
		if (url.includes(ME_PATH)) {
			const headers = new Headers(init?.headers);
			capturedMeCookie = headers.get('Cookie');
			return new Response(meStatus === 200 ? JSON.stringify({ email: 'ada@a-square.org' }) : '', {
				status: meStatus,
				headers: { 'Content-Type': 'application/json' },
			});
		}

		return originalFetch(input, init);
	};
});

afterEach(() => {
	globalThis.fetch = originalFetch;
});

describe('GET /api/auth/session', () => {
	it('returns UNAUTHENTICATED when identity_access is missing', async () => {
		const response = await SELF.fetch('https://example.com/api/auth/session', {
			headers: { Accept: 'application/json' },
		});

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({ result: 'UNAUTHENTICATED' });
	});

	it('returns AUTHENTICATED when Host /api/v1/me accepts identity_access', async () => {
		meStatus = 200;
		const response = await SELF.fetch('https://example.com/api/auth/session', {
			headers: {
				Accept: 'application/json',
				Cookie: 'identity_access=valid-access',
			},
		});

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({
			result: 'AUTHENTICATED',
			continueUrl: MFA_CHALLENGE_URL,
		});
		expect(capturedMeCookie).toContain('identity_access=valid-access');
	});
});

describe('POST /api/auth/login pass-through', () => {
	it('skips password verification when identity_access is valid', async () => {
		meStatus = 200;
		const response = await SELF.fetch('https://example.com/api/auth/login', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
				Cookie: 'identity_access=valid-access',
			},
			body: JSON.stringify({
				email: 'ada@a-square.org',
				password: 'CorrectHorse-12',
			}),
		});

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({
			result: 'ALREADY_AUTHENTICATED',
			continueUrl: MFA_CHALLENGE_URL,
		});
	});

	it('keeps the current login flow when identity_access is missing', async () => {
		const response = await SELF.fetch('https://example.com/api/auth/login', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				email: '   ',
				password: '',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
	});
});
