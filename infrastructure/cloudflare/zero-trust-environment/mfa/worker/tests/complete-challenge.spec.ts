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
		const url =
			typeof input === 'string'
				? input
				: input instanceof URL
					? input.href
					: input.url;

		if (url.includes(BACKEND_PATH)) {
			if (backendShouldFail) {
				throw new TypeError('Network connection lost.');
			}

			const headers = new Headers(init?.headers);
			capturedBackend = {
				url: new URL(url).pathname,
				authorization: headers.get('Authorization'),
				body: init?.body ? JSON.parse(String(init.body)) : undefined,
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

describe('POST /mfa/challenges/complete', () => {
	it('returns VALIDATION_ERROR when code is missing', async () => {
		const response = await SELF.fetch('https://example.com/mfa/challenges/complete', {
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

	it('returns INVALID_PROOF when cookie and body proof are missing', async () => {
		const response = await SELF.fetch('https://example.com/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456' }),
		});

		expect(response.status).toBe(401);
		expect(await response.json()).toEqual({
			result: 'INVALID_PROOF',
			message: 'Your verification session expired. Sign in again.',
		});
	});

	it('returns INVALID_PROOF for an invalid body proof', async () => {
		const response = await SELF.fetch('https://example.com/mfa/challenges/complete', {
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
			message: 'Your verification session expired. Sign in again.',
		});
	});

	it('returns SIGNED_IN and clears the cookie when the backend accepts the code', async () => {
		backendStatus = 200;
		backendBody = {};

		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
				Cookie: `mfa_pending=${encodeURIComponent(proof)}`,
			},
			body: JSON.stringify({ code: '123456' }),
		});

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({ result: 'SIGNED_IN' });

		const cleared = readSetCookie(response, 'mfa_pending');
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
		const response = await SELF.fetch('https://example.com/mfa/challenges/complete', {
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
			message: 'That code could not be verified. Try again.',
		});
		expect(capturedBackend?.body).toEqual({
			mfaPendingProof: proof,
			code: '000000',
		});
	});

	it('returns SERVER_ERROR when the backend is unavailable', async () => {
		backendShouldFail = true;

		const proof = await signTestMfaPendingProof();
		const response = await SELF.fetch('https://example.com/mfa/challenges/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456', proof }),
		});

		expect(response.status).toBe(500);
		expect(await response.json()).toEqual({
			result: 'SERVER_ERROR',
			message: 'Something went wrong on our side. Try again shortly.',
		});
	});
});
