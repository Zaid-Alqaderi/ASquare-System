import { SELF } from 'cloudflare:test';
import { describe, expect, it } from 'vitest';

const IDENTITY_ORIGIN = 'http://localhost:3000';

describe('activation routes', () => {
	it('returns VALIDATION_ERROR when validate token is missing', async () => {
		const response = await SELF.fetch('https://example.com/api/activation/validate', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				token: '   ',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
	});

	it('returns VALIDATION_ERROR when complete password is missing', async () => {
		const response = await SELF.fetch('https://example.com/api/activation/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				password: '',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
	});

	it('rejects a client-supplied activationProof in the complete body', async () => {
		const response = await SELF.fetch('https://example.com/api/activation/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				password: 'CorrectHorse-12',
				activationProof: 'browser-supplied-proof',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
	});

	it('returns ACTIVATION_PROOF_MISSING when the cookie is absent', async () => {
		const response = await SELF.fetch('https://example.com/api/activation/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				password: 'CorrectHorse-12',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'ACTIVATION_PROOF_MISSING',
			message: 'This activation link is invalid or has expired.',
		});
		expect(response.headers.get('Set-Cookie')).toBeNull();
	});

	it('does not set a cookie when POST /api/activation/validate is given an invalid token', async () => {
		const response = await SELF.fetch('https://example.com/api/activation/validate', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				token: 'not-real',
			}),
		});

		expect(response.status).toBeGreaterThanOrEqual(400);
		const payload = (await response.json()) as { result: string };
		expect(payload.result).not.toBe('ACTIVATION_VALID');
		expect(response.headers.get('Set-Cookie')).toBeNull();
	});
});

describe('CORS', () => {
	it('answers the credentialed preflight for the Human Identity origin', async () => {
		const response = await SELF.fetch('https://example.com/api/activation/validate', {
			method: 'OPTIONS',
			headers: {
				Origin: IDENTITY_ORIGIN,
				'Access-Control-Request-Method': 'POST',
				'Access-Control-Request-Headers': 'content-type,accept',
			},
		});

		expect(response.status).toBe(204);
		expect(response.headers.get('Access-Control-Allow-Origin')).toBe(IDENTITY_ORIGIN);
		expect(response.headers.get('Access-Control-Allow-Credentials')).toBe('true');
		expect(response.headers.get('Access-Control-Allow-Headers')).toBe('Accept, Content-Type');
		expect(response.headers.get('Access-Control-Allow-Methods')).toBe('GET, POST, OPTIONS');
		expect(response.headers.get('Vary')).toBe('Origin');
	});

	it('does not use a wildcard origin when Origin is present', async () => {
		const response = await SELF.fetch('https://example.com/api/activation/complete', {
			method: 'OPTIONS',
			headers: {
				Origin: 'https://evil.example',
				'Access-Control-Request-Method': 'POST',
			},
		});

		expect(response.status).toBe(204);
		expect(response.headers.get('Access-Control-Allow-Origin')).not.toBe('*');
		expect(response.headers.get('Access-Control-Allow-Origin')).toBeNull();
		expect(response.headers.get('Access-Control-Allow-Credentials')).toBeNull();
	});
});
