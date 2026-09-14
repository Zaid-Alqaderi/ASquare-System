import { SELF } from 'cloudflare:test';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { readCookieAttribute, readSetCookie } from './fixtures/sign-test-proof';

const WORKER_SECRET = 'test-worker-secret';
const VALIDATE_PATH = '/internal-api/v1/mfa/enrollment/validate';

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

		if (url.includes('/internal-api/v1/mfa/enrollment/')) {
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

describe('POST /api/enrollment/validate', () => {
	it('sets the enrollment cookie and omits the proof from the JSON body', async () => {
		backendStatus = 200;
		backendBody = {
			result: 'ENROLLMENT_VALID',
			enrollmentProof: 'enrollment-jwt',
		};

		const response = await SELF.fetch('https://example.com/api/enrollment/validate', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ token: 'opaque-token' }),
		});

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({ result: 'ENROLLMENT_VALID' });

		const setCookie = readSetCookie(response, 'mfa_enrollment_proof');
		expect(setCookie).toBeDefined();
		expect(setCookie!.startsWith('mfa_enrollment_proof=')).toBe(true);
		expect(readCookieAttribute(setCookie!, 'HttpOnly')).toBe('true');
		expect(readCookieAttribute(setCookie!, 'Path')).toBe('/');
		expect(readCookieAttribute(setCookie!, 'SameSite')).toBe('Lax');
		expect(readCookieAttribute(setCookie!, 'Max-Age')).toBe('900');
		expect(capturedBackend?.url).toBe(VALIDATE_PATH);
		expect(capturedBackend?.authorization).toBe(`Bearer ${WORKER_SECRET}`);
		expect(capturedBackend?.body).toEqual({ token: 'opaque-token' });
	});

	it('does not set a cookie when the token is invalid', async () => {
		backendStatus = 400;
		backendBody = { title: 'identity_invalid_enrollment' };

		const response = await SELF.fetch('https://example.com/api/enrollment/validate', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ token: 'unknown' }),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'INVALID_ENROLLMENT',
			message: 'This MFA enrollment link is invalid or has expired.',
		});
		expect(readSetCookie(response, 'mfa_enrollment_proof')).toBeUndefined();
	});
});

describe('POST /api/enrollment/complete', () => {
	it('returns ENROLLMENT_PROOF_MISSING when the cookie is absent', async () => {
		const response = await SELF.fetch('https://example.com/api/enrollment/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({ code: '123456' }),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'ENROLLMENT_PROOF_MISSING',
			message: 'This MFA enrollment link is invalid or has expired.',
		});
		expect(capturedBackend).toBeUndefined();
	});

	it('rejects a client-supplied enrollmentProof in the complete body', async () => {
		const response = await SELF.fetch('https://example.com/api/enrollment/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				code: '123456',
				enrollmentProof: 'browser-supplied-proof',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
		expect(capturedBackend).toBeUndefined();
	});
});

describe('POST /api/enrollment/setup', () => {
	it('rejects a client-supplied enrollmentProof in the setup body', async () => {
		const response = await SELF.fetch('https://example.com/api/enrollment/setup', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				enrollmentProof: 'browser-supplied-proof',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
		expect(capturedBackend).toBeUndefined();
	});
});
