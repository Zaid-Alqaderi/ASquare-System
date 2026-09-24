import { afterEach, describe, expect, it, vi } from 'vitest';
import { sendMachineClientAuthenticateRequest } from '../../src/infrastructure/internal-api/internal-api.client';

describe('sendMachineClientAuthenticateRequest', () => {
	afterEach(() => {
		vi.unstubAllGlobals();
		vi.unstubAllEnvs();
	});

	it('forwards the client headers and the worker bearer token to the backend', async () => {
		vi.stubEnv('BACKEND_BASE_URL', 'http://127.0.0.1:18080');
		vi.stubEnv('WORKER_SECRET_KEY', 'test-worker-secret');

		let capturedRequest: Request | undefined;
		vi.stubGlobal(
			'fetch',
			vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
				capturedRequest = new Request(input, init);
				return new Response(JSON.stringify({ machineClientId: 'id', clientId: 'client', name: 'Client' }), {
					status: 200,
					headers: { 'Content-Type': 'application/json' },
				});
			}),
		);

		const result = await sendMachineClientAuthenticateRequest('client-id-value', 'client-secret-value');

		expect(result.status).toBe(200);
		expect(capturedRequest?.method).toBe('POST');
		expect(capturedRequest?.url).toBe('http://127.0.0.1:18080/internal-api/v1/machine-clients/authenticate');
		expect(capturedRequest?.headers.get('Authorization')).toBe('Bearer test-worker-secret');
		expect(capturedRequest?.headers.get('X-Client-Id')).toBe('client-id-value');
		expect(capturedRequest?.headers.get('X-Client-Secret')).toBe('client-secret-value');
	});

	it('throws when WORKER_SECRET_KEY is not configured', async () => {
		vi.stubEnv('BACKEND_BASE_URL', 'http://127.0.0.1:18080');
		vi.stubEnv('WORKER_SECRET_KEY', '');

		await expect(sendMachineClientAuthenticateRequest('client-id-value', 'client-secret-value')).rejects.toThrow(
			'WORKER_SECRET_KEY is not set',
		);
	});
});
