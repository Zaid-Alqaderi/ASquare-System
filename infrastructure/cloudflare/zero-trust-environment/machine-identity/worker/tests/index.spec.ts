import { SELF } from 'cloudflare:test';
import { describe, expect, it } from 'vitest';

describe('machine identity worker', () => {
	it('responds to /health', async () => {
		const response = await SELF.fetch('https://example.com/health');

		expect(response.status).toBe(200);
		expect(await response.json()).toEqual({ status: 'healthy' });
	});

	it('rejects /machine-clients/authenticate when X-Client-Id is missing', async () => {
		const response = await SELF.fetch('https://example.com/machine-clients/authenticate', {
			method: 'POST',
			headers: {
				'X-Client-Secret': 'a-secret',
			},
		});

		expect(response.status).toBe(401);
		expect(await response.json()).toEqual({
			status: 401,
			title: 'identity_unauthorized',
			detail: 'X-Client-Id and X-Client-Secret headers are required.',
		});
	});

	it('rejects /machine-clients/authenticate when X-Client-Secret is missing', async () => {
		const response = await SELF.fetch('https://example.com/machine-clients/authenticate', {
			method: 'POST',
			headers: {
				'X-Client-Id': 'a-client-id',
			},
		});

		expect(response.status).toBe(401);
		expect(await response.json()).toEqual({
			status: 401,
			title: 'identity_unauthorized',
			detail: 'X-Client-Id and X-Client-Secret headers are required.',
		});
	});

	it('rejects /machine-clients/authenticate when both headers are missing', async () => {
		const response = await SELF.fetch('https://example.com/machine-clients/authenticate', {
			method: 'POST',
		});

		expect(response.status).toBe(401);
	});
});
