import { SELF } from 'cloudflare:test';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { readCookieAttribute, readSetCookie } from './fixtures/cookies';

const IDENTITY_ORIGIN = 'http://localhost:3000';

describe('mfa worker', () => {
	it('responds to /api/health', async () => {
		const response = await SELF.fetch('https://example.com/api/health');

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({ status: 'healthy' });
	});
});

describe('POST /api/handoff CORS', () => {
	it('answers the credentialed preflight for the Human Identity origin', async () => {
		const response = await SELF.fetch('https://example.com/api/handoff', {
			method: 'OPTIONS',
			headers: {
				Origin: IDENTITY_ORIGIN,
				'Access-Control-Request-Method': 'POST',
				'Access-Control-Request-Headers': 'authorization,accept',
			},
		});

		expect(response.status).toBe(204);
		expect(response.headers.get('Access-Control-Allow-Origin')).toBe(IDENTITY_ORIGIN);
		expect(response.headers.get('Access-Control-Allow-Credentials')).toBe('true');
		expect(response.headers.get('Access-Control-Allow-Headers')).toBe('Accept, Authorization');
		expect(response.headers.get('Access-Control-Allow-Methods')).toBe('POST, OPTIONS');
		expect(response.headers.get('Vary')).toBe('Origin');
	});
});

const WORKER_SECRET = 'test-worker-secret';
const VALIDATE_PATH = '/internal-api/v1/mfa/pending-proofs/validate';
const OPAQUE_PROOF = 'q3Vn0m-opaque_proof-value';

type CapturedBackend = { url: string; authorization: string | null; body: unknown };

let calls: CapturedBackend[] = [];
let backendStatus = 200;
let backendBody: unknown = {};
let backendShouldFail = false;
const originalFetch = globalThis.fetch;

beforeEach(() => {
	calls = [];
	backendStatus = 200;
	backendBody = { expiresAtUnixSeconds: nowSeconds() + 300 };
	backendShouldFail = false;

	globalThis.fetch = async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
		const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
		if (!url.includes(VALIDATE_PATH)) {
			return originalFetch(input, init);
		}

		if (backendShouldFail) {
			throw new TypeError('Network connection lost.');
		}

		calls.push({
			url: new URL(url).pathname,
			authorization: new Headers(init?.headers).get('Authorization'),
			body: init?.body ? JSON.parse(String(init.body)) : undefined,
		});
		return new Response(JSON.stringify(backendBody), {
			status: backendStatus,
			headers: { 'Content-Type': 'application/json' },
		});
	};
});

afterEach(() => {
	globalThis.fetch = originalFetch;
});

describe('POST /api/handoff', () => {
	it('returns 401 without calling the backend when the Authorization header is missing', async () => {
		const response = await SELF.fetch('https://example.com/api/handoff', {
			method: 'POST',
			headers: { Origin: IDENTITY_ORIGIN, Accept: 'application/json' },
		});

		expect(response.status).toBe(401);
		expect(response.headers.get('Set-Cookie')).toBeNull();
		expect(calls).toHaveLength(0);
	});

	it('returns 401 without calling the backend when the Bearer scheme is malformed', async () => {
		const response = await SELF.fetch('https://example.com/api/handoff', {
			method: 'POST',
			headers: { Origin: IDENTITY_ORIGIN, Authorization: 'Bearer' },
		});

		expect(response.status).toBe(401);
		expect(response.headers.get('Set-Cookie')).toBeNull();
		expect(calls).toHaveLength(0);
	});

	it('asks the backend to validate the proof, authenticating with the worker secret', async () => {
		const response = await postHandoff(OPAQUE_PROOF);

		expect(response.status).toBe(204);
		expect(calls).toEqual([
			{
				url: VALIDATE_PATH,
				authorization: `Bearer ${WORKER_SECRET}`,
				body: { mfaPendingProof: OPAQUE_PROOF },
			},
		]);
	});

	it('returns 401 and sets no cookie when the backend rejects the proof', async () => {
		backendStatus = 401;
		backendBody = { title: 'identity_unauthorized', detail: 'The MFA pending proof is invalid.' };

		const response = await postHandoff(OPAQUE_PROOF);

		expect(response.status).toBe(401);
		expect(response.headers.get('Set-Cookie')).toBeNull();
	});

	it('does not trust a proof that merely looks like a valid signed JWT', async () => {
		backendStatus = 401;
		backendBody = { title: 'identity_unauthorized', detail: 'The MFA pending proof is invalid.' };
		const jwtShaped = `${btoa('{"alg":"RS256"}')}.${btoa('{"exp":9999999999,"purpose":"mfa-login"}')}.c2ln`;

		const response = await postHandoff(jwtShaped);

		expect(response.status).toBe(401);
		expect(calls).toHaveLength(1);
	});

	it('returns 401 when the backend reports the proof expired or already used', async () => {
		backendStatus = 410;
		backendBody = { title: 'identity_expired' };
		expect((await postHandoff(OPAQUE_PROOF)).status).toBe(401);

		backendStatus = 401;
		backendBody = { title: 'identity_unauthorized', detail: 'The MFA pending proof is invalid.' };
		expect((await postHandoff(OPAQUE_PROOF)).status).toBe(401);
	});

	it('returns 401 when the backend says valid but reports an expiry already in the past', async () => {
		backendBody = { expiresAtUnixSeconds: nowSeconds() - 5 };

		const response = await postHandoff(OPAQUE_PROOF);

		expect(response.status).toBe(401);
		expect(response.headers.get('Set-Cookie')).toBeNull();
	});

	it('returns 503 and sets no cookie when the backend is unreachable or failing', async () => {
		backendShouldFail = true;
		const unreachable = await postHandoff(OPAQUE_PROOF);
		expect(unreachable.status).toBe(503);
		expect(unreachable.headers.get('Set-Cookie')).toBeNull();

		backendShouldFail = false;
		backendStatus = 500;
		backendBody = {};
		expect((await postHandoff(OPAQUE_PROOF)).status).toBe(503);
	});

	it('returns 502 when Identity rejects the worker secret', async () => {
		backendStatus = 401;
		backendBody = { title: 'identity_unauthorized', detail: 'Worker authentication is required.' };

		const response = await postHandoff(OPAQUE_PROOF);

		expect(response.status).toBe(502);
		expect(response.headers.get('Set-Cookie')).toBeNull();
	});

	it('returns 204 with a host-only HttpOnly cookie whose Max-Age is capped at 300', async () => {
		backendBody = { expiresAtUnixSeconds: nowSeconds() + 3600 };

		const response = await postHandoff(OPAQUE_PROOF);
		const setCookie = readSetCookie(response, 'mfa_pending');

		expect(response.status).toBe(204);
		expect(response.headers.get('Cache-Control')).toBe('no-store');
		expect(setCookie).toBeTruthy();
		expect(readCookieAttribute(setCookie!, 'HttpOnly')).toBe('true');
		expect(readCookieAttribute(setCookie!, 'Path')).toBe('/');
		expect(readCookieAttribute(setCookie!, 'SameSite')).toBe('Lax');
		expect(setCookie!.toLowerCase().includes('domain=')).toBe(false);
		expect(Number(readCookieAttribute(setCookie!, 'Max-Age'))).toBeLessThanOrEqual(300);
		expect(Number(readCookieAttribute(setCookie!, 'Max-Age'))).toBeGreaterThan(0);
		expect(decodeURIComponent(setCookie!.split(';')[0].slice('mfa_pending='.length))).toBe(OPAQUE_PROOF);
	});

	it('shortens the cookie to the time the backend says remains', async () => {
		backendBody = { expiresAtUnixSeconds: nowSeconds() + 90 };

		const response = await postHandoff(OPAQUE_PROOF);
		const maxAge = Number(readCookieAttribute(readSetCookie(response, 'mfa_pending')!, 'Max-Age'));

		expect(response.status).toBe(204);
		expect(maxAge).toBeGreaterThan(0);
		expect(maxAge).toBeLessThanOrEqual(90);
	});
});

function nowSeconds() {
	return Math.floor(Date.now() / 1000);
}

async function postHandoff(proof: string) {
	return SELF.fetch('https://example.com/api/handoff', {
		method: 'POST',
		headers: {
			Origin: IDENTITY_ORIGIN,
			Accept: 'application/json',
			Authorization: `Bearer ${proof}`,
		},
	});
}
