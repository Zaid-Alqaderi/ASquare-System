import { SELF } from 'cloudflare:test';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { readCookieAttribute, readSetCookie, signTestMfaPendingProof } from './fixtures/sign-test-proof';

const WORKER_SECRET = 'test-worker-secret';
const BACKEND_PATH = '/internal-api/v1/mfa/challenges/complete';

type CapturedBackend = {
	url: string;
	authorization: string | null;
	body: unknown;
};

let capturedBackend: CapturedBackend | undefined;
let backendStatus = 200;
let backendBody: unknown = {};
let backendShouldFail = false;
const originalFetch = globalThis.fetch;

beforeEach(() => {
	capturedBackend = undefined;
	backendStatus = 200;
	backendBody = {};
	backendShouldFail = false;

	globalThis.fetch = async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
		const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;

		if (url.includes(BACKEND_PATH)) {
			if (backendShouldFail) {
				throw new TypeError('Network connection lost.');
			}

			const headers = new Headers(init?.headers);
			const rawBody = init?.body ? String(init.body) : undefined;
			let body: unknown = undefined;
			if (rawBody) {
				try {
					body = JSON.parse(rawBody);
				} catch {
					body = rawBody;
				}
			}

			capturedBackend = {
				url: new URL(url).pathname,
				authorization: headers.get('Authorization'),
				body,
			};

			return new Response(JSON.stringify(backendBody), {
				status: backendStatus,
				headers: { 'Content-Type': 'application/json' },
			});
		}

		return originalFetch(input, init);
	};
});

afterEach(() => {
	globalThis.fetch = originalFetch;
});

describe('POST /api/mfa/challenges/complete', () => {
	it('returns VALIDATION_ERROR when code is missing', async () => {
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
	});

	it('returns PENDING_MISSING when cookie and body proof are missing', async () => {
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456' }),
		});

		expect(response.status).toBe(401);
		expect(await response.json()).toEqual({
			result: 'PENDING_MISSING',
			message: 'Your verification session is missing. Please sign in again.',
		});
	});

	it('returns INVALID_PROOF for an invalid body proof', async () => {
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456', proof: 'not-a-jwt' }),
		});

		expect(response.status).toBe(401);
		expect(await response.json()).toEqual({
			result: 'INVALID_PROOF',
			message: 'Your verification session is no longer valid. Please sign in again.',
		});
	});

	it('returns EXPIRED for an expired body proof', async () => {
		const proof = await signTestMfaPendingProof({ expiresInSeconds: -120 });
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456', proof }),
		});

		expect(response.status).toBe(410);
		expect(await response.json()).toEqual({
			result: 'EXPIRED',
			message: 'Your login session has expired. Please sign in again.',
		});
		expect(capturedBackend).toBeUndefined();
	});

	it('returns SIGNED_IN and clears the cookie when the backend accepts the code', async () => {
		backendStatus = 200;
		backendBody = {
			sessionId: '11111111-1111-4111-8111-111111111111',
			refreshToken: 'refresh-token',
			accessToken: 'access-token',
		};

		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
				Cookie: `mfa_pending=${encodeURIComponent(proof)}`,
			},
			body: JSON.stringify({ code: '123456' }),
		});

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({
			result: 'SIGNED_IN',
		});

		const access = readSetCookie(response, 'identity_access');
		const refresh = readSetCookie(response, 'identity_refresh');
		const cleared = readSetCookie(response, 'mfa_pending');
		expect(access).toBeDefined();
		expect(refresh).toBeDefined();
		expect(readCookieAttribute(access!, 'HttpOnly')).toBe('true');
		expect(readCookieAttribute(refresh!, 'HttpOnly')).toBe('true');
		expect(readCookieAttribute(access!, 'Max-Age')).toBe('900');
		expect(readCookieAttribute(refresh!, 'Max-Age')).toBe('1209600');
		expect(cleared).toBeDefined();
		expect(readCookieAttribute(cleared!, 'Max-Age')).toBe('0');

		expect(capturedBackend?.url).toBe(BACKEND_PATH);
		expect(capturedBackend?.authorization).toBe(`Bearer ${WORKER_SECRET}`);
		expect(capturedBackend?.body).toEqual({
			mfaPendingProof: proof,
			code: '123456',
		});
	});

	it('returns INVALID_CODE when the backend reports identity_mfa_failed', async () => {
		backendStatus = 401;
		backendBody = { title: 'identity_mfa_failed' };

		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '000000', proof }),
		});

		expect(response.status).toBe(401);
		expect(await response.json()).toEqual({
			result: 'INVALID_CODE',
			message: 'The authentication code is incorrect.',
		});
		expect(capturedBackend?.body).toEqual({
			mfaPendingProof: proof,
			code: '000000',
		});
	});

	it('returns WORKER_AUTH_FAILED when Identity rejects the worker secret', async () => {
		backendStatus = 401;
		backendBody = {
			title: 'identity_unauthorized',
			detail: 'Worker authentication is required.',
		};

		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456', proof }),
		});

		expect(response.status).toBe(502);
		expect(await response.json()).toEqual({
			result: 'WORKER_AUTH_FAILED',
			message: 'The authentication service could not authenticate with the backend.',
		});
	});

	it('returns EXPIRED when Identity reports identity_expired', async () => {
		backendStatus = 401;
		backendBody = { title: 'identity_expired' };

		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456', proof }),
		});

		expect(response.status).toBe(410);
		expect(await response.json()).toEqual({
			result: 'EXPIRED',
			message: 'Your login session has expired. Please sign in again.',
		});
	});

	it('accepts urlencoded code with the pending cookie', async () => {
		backendStatus = 200;
		backendBody = {
			sessionId: '11111111-1111-4111-8111-111111111111',
			refreshToken: 'refresh-token',
			accessToken: 'access-token',
		};

		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/x-www-form-urlencoded',
				Cookie: `mfa_pending=${encodeURIComponent(proof)}`,
			},
			body: 'code=123456',
		});

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({
			result: 'SIGNED_IN',
		});
		expect(readSetCookie(response, 'identity_access')).toBeDefined();
		expect(readSetCookie(response, 'identity_refresh')).toBeDefined();
		expect(capturedBackend?.authorization).toBe(`Bearer ${WORKER_SECRET}`);
		expect(capturedBackend?.body).toEqual({
			mfaPendingProof: proof,
			code: '123456',
		});
	});

	it('returns UNAVAILABLE when the backend is unreachable', async () => {
		backendShouldFail = true;

		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/api/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456', proof }),
		});

		expect(response.status).toBe(503);
		expect(await response.json()).toEqual({
			result: 'UNAVAILABLE',
			message: 'Unable to reach the authentication service.',
		});
	});
});
