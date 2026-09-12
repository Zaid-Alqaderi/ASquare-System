import { SELF } from 'cloudflare:test';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { signTestMfaPendingProof } from './fixtures/sign-test-proof';

const LOGIN_URL = 'http://localhost:3000/login';
const MAIN_FRONTEND_URL = 'http://localhost:3002';
const ME_PATH = '/api/v1/me';

let meStatus = 401;
const originalFetch = globalThis.fetch;

beforeEach(() => {
	meStatus = 401;
	globalThis.fetch = async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
		const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
		if (url.includes(ME_PATH)) {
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

describe('GET /challenge pass-through', () => {
	it('redirects to the main frontend when identity_access is valid', async () => {
		meStatus = 200;
		const response = await SELF.fetch('https://example.com/challenge', {
			redirect: 'manual',
			headers: { Cookie: 'identity_access=valid-access' },
		});

		expect(response.status).toBe(302);
		expect(response.headers.get('Location')).toBe(MAIN_FRONTEND_URL);
	});

	it('keeps the MFA cookie gate when identity_access is missing', async () => {
		const response = await SELF.fetch('https://example.com/challenge', { redirect: 'manual' });

		expect(response.status).toBe(302);
		expect(response.headers.get('Location')).toBe(LOGIN_URL);
	});

	it('keeps the MFA cookie gate when identity_access is invalid', async () => {
		meStatus = 401;
		const response = await SELF.fetch('https://example.com/challenge', {
			redirect: 'manual',
			headers: { Cookie: 'identity_access=expired-access' },
		});

		expect(response.status).toBe(302);
		expect(response.headers.get('Location')).toBe(LOGIN_URL);
	});

	it('does not treat a ?code= query as verification', async () => {
		const response = await SELF.fetch('https://example.com/challenge?code=123456', {
			redirect: 'manual',
		});

		expect(response.status).toBe(302);
		expect(response.headers.get('Location')).toBe(LOGIN_URL);
	});

	it('skips TOTP even when an MFA pending cookie is also present', async () => {
		meStatus = 200;
		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/challenge', {
			redirect: 'manual',
			headers: {
				Cookie: `identity_access=valid-access; mfa_pending=${encodeURIComponent(proof)}`,
			},
		});

		expect(response.status).toBe(302);
		expect(response.headers.get('Location')).toBe(MAIN_FRONTEND_URL);
	});
});
