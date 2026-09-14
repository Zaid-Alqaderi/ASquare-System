import { SELF } from 'cloudflare:test';
import { describe, expect, it } from 'vitest';
import { readCookieAttribute, readSetCookie, signTestMfaPendingProof } from './fixtures/sign-test-proof';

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

describe('POST /api/handoff', () => {
	it('returns 401 when the Authorization header is missing', async () => {
		const response = await SELF.fetch('https://example.com/api/handoff', {
			method: 'POST',
			headers: { Origin: IDENTITY_ORIGIN, Accept: 'application/json' },
		});

		expect(response.status).toBe(401);
		expect(response.headers.get('Set-Cookie')).toBeNull();
	});

	it('returns 401 when the Bearer scheme is malformed', async () => {
		const response = await SELF.fetch('https://example.com/api/handoff', {
			method: 'POST',
			headers: {
				Origin: IDENTITY_ORIGIN,
				Authorization: 'Bearer',
			},
		});

		expect(response.status).toBe(401);
		expect(response.headers.get('Set-Cookie')).toBeNull();
	});

	it('returns 401 for the wrong algorithm', async () => {
		const proof = await signTestMfaPendingProof({ alg: 'HS256' });
		const response = await postHandoff(proof);
		expect(response.status).toBe(401);
		expect(response.headers.get('Set-Cookie')).toBeNull();
	});

	it('returns 401 for the wrong issuer', async () => {
		const proof = await signTestMfaPendingProof({ issuer: 'other-issuer' });
		const response = await postHandoff(proof);
		expect(response.status).toBe(401);
	});

	it('returns 401 for the wrong audience', async () => {
		const proof = await signTestMfaPendingProof({ audience: 'human-identity-worker' });
		const response = await postHandoff(proof);
		expect(response.status).toBe(401);
	});

	it('returns 401 for the wrong purpose', async () => {
		const proof = await signTestMfaPendingProof({ purpose: 'mfa-enroll' });
		const response = await postHandoff(proof);
		expect(response.status).toBe(401);
	});

	it('returns 401 when exp is missing', async () => {
		const proof = await signTestMfaPendingProof({ omitExp: true });
		const response = await postHandoff(proof);
		expect(response.status).toBe(401);
	});

	it('returns 401 for an expired token', async () => {
		const proof = await signTestMfaPendingProof({ expiresInSeconds: -120 });
		const response = await postHandoff(proof);
		expect(response.status).toBe(401);
	});

	it('returns 204 with a host-only HttpOnly cookie whose Max-Age is capped at 300', async () => {
		const proof = await signTestMfaPendingProof({ expiresInSeconds: 3600 });
		const response = await postHandoff(proof);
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
		expect(decodeURIComponent(setCookie!.split(';')[0].slice('mfa_pending='.length))).toBe(proof);
	});
});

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
