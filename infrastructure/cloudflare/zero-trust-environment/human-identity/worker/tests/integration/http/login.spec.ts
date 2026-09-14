import { SELF } from 'cloudflare:test';
import { describe, expect, it } from 'vitest';

describe('human identity worker', () => {
	it('responds to /api/health', async () => {
		const response = await SELF.fetch('https://example.com/api/health');

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({ status: 'healthy' });
	});

	it('returns VALIDATION_ERROR when login credentials are missing', async () => {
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

	it('returns VALIDATION_ERROR for a non a-square.org email', async () => {
		const response = await SELF.fetch('https://example.com/api/auth/login', {
			method: 'POST',
			headers: {
				Accept: 'application/json',
				'Content-Type': 'application/json',
			},
			body: JSON.stringify({
				email: 'ada@gmail.com',
				password: 'CorrectHorse-12',
			}),
		});

		expect(response.status).toBe(400);
		expect(await response.json()).toEqual({
			result: 'VALIDATION_ERROR',
			message: 'Invalid request.',
		});
	});
});
