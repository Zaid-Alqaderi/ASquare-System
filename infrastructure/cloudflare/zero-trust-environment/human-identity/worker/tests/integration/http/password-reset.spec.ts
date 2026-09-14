import { SELF } from 'cloudflare:test';
import { describe, expect, it } from 'vitest';

describe('password reset routes', () => {
	it('returns VALIDATION_ERROR when forgot-password email is invalid', async () => {
		const response = await SELF.fetch('https://example.com/api/auth/forgot-password', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				email: 'not-an-email',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
	});

	it('returns TOKEN_INVALID when complete is missing the proof cookie', async () => {
		const response = await SELF.fetch('https://example.com/api/reset-password/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				newPassword: 'CorrectHorse-12',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'TOKEN_INVALID',
			message: 'This password reset link is invalid or has expired.',
		});
	});

	it('rejects a client-supplied passwordResetProof in the complete body', async () => {
		const response = await SELF.fetch('https://example.com/api/reset-password/complete', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				newPassword: 'CorrectHorse-12',
				passwordResetProof: 'browser-supplied-proof',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
	});

	it('redirects invalid validate tokens to forgot-password', async () => {
		const response = await SELF.fetch('https://example.com/api/reset-password/validate?token=not-real', {
			method: 'GET',
			redirect: 'manual',
		});

		expect(response.status).toBe(302);
		expect(response.headers.get('Location')).toBe('http://localhost:3000/forgot-password?reason=invalid');
		expect(response.headers.get('Set-Cookie')).toContain('password_reset_proof=');
		expect(response.headers.get('Set-Cookie')).toContain('Max-Age=0');
	});
});
