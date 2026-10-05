import { describe, expect, it, vi } from 'vitest';
import { handleGatewayRequest, type GatewayBindings } from '../src/routing/handle-request';

function createBindings() {
	const humanIdentityApi = { fetch: vi.fn(async () => new Response('hi-api')) };
	const humanIdentityFrontend = { fetch: vi.fn(async () => new Response('hi-fe')) };
	const mfaApi = { fetch: vi.fn(async () => new Response('mfa-api')) };
	const mfaFrontend = { fetch: vi.fn(async () => new Response('mfa-fe')) };
	const machineIdentityApi = { fetch: vi.fn(async () => new Response('mi-api')) };

	return {
		bindings: {
			HUMAN_IDENTITY_API: humanIdentityApi,
			HUMAN_IDENTITY_FRONTEND: humanIdentityFrontend,
			MFA_API: mfaApi,
			MFA_FRONTEND: mfaFrontend,
			MACHINE_IDENTITY_API: machineIdentityApi,
		} as unknown as GatewayBindings,
		humanIdentityApi,
		humanIdentityFrontend,
		mfaApi,
		mfaFrontend,
		machineIdentityApi,
	};
}

describe('handleGatewayRequest', () => {
	it('forwards Human Identity pages to the frontend binding', async () => {
		const { bindings, humanIdentityApi, humanIdentityFrontend } = createBindings();
		const request = new Request('https://human-identity.a-square.org/login', {
			headers: { Host: 'human-identity.a-square.org' },
		});

		const response = await handleGatewayRequest(request, bindings);
		expect(response.status).toBe(200);
		expect(await response.text()).toBe('hi-fe');
		expect(humanIdentityFrontend.fetch).toHaveBeenCalledOnce();
		expect(humanIdentityApi.fetch).not.toHaveBeenCalled();
	});

	it('forwards /api/* to the API binding', async () => {
		const { bindings, humanIdentityApi, humanIdentityFrontend } = createBindings();
		const request = new Request('https://human-identity.a-square.org/api/auth/login', {
			method: 'POST',
			headers: { Host: 'human-identity.a-square.org', 'Content-Type': 'application/json' },
			body: JSON.stringify({ email: 'a@a-square.org', password: 'x' }),
		});

		const response = await handleGatewayRequest(request, bindings);
		expect(await response.text()).toBe('hi-api');
		expect(humanIdentityApi.fetch).toHaveBeenCalledOnce();
		expect(humanIdentityFrontend.fetch).not.toHaveBeenCalled();
	});

	it('keeps exact /reset-password on the frontend and /api/reset-password/* on the API', async () => {
		const { bindings, humanIdentityApi, humanIdentityFrontend } = createBindings();

		const page = await handleGatewayRequest(
			new Request('https://human-identity.a-square.org/reset-password', {
				headers: { Host: 'human-identity.a-square.org' },
			}),
			bindings,
		);
		expect(await page.text()).toBe('hi-fe');

		const api = await handleGatewayRequest(
			new Request('https://human-identity.a-square.org/api/reset-password/validate?token=abc', {
				headers: { Host: 'human-identity.a-square.org' },
			}),
			bindings,
		);
		expect(await api.text()).toBe('hi-api');
		expect(humanIdentityFrontend.fetch).toHaveBeenCalledOnce();
		expect(humanIdentityApi.fetch).toHaveBeenCalledOnce();
	});

	it('forwards MFA pages to the MFA frontend binding', async () => {
		const { bindings, mfaApi, mfaFrontend } = createBindings();

		for (const path of ['/challenge', '/enrollment']) {
			mfaFrontend.fetch.mockClear();
			mfaApi.fetch.mockClear();

			const response = await handleGatewayRequest(
				new Request(`https://mfa.a-square.org${path}`, {
					headers: { Host: 'mfa.a-square.org' },
				}),
				bindings,
			);

			expect(response.status).toBe(200);
			expect(await response.text()).toBe('mfa-fe');
			expect(mfaFrontend.fetch).toHaveBeenCalledOnce();
			expect(mfaApi.fetch).not.toHaveBeenCalled();
		}
	});

	it('forwards MFA /api/* to the MFA API binding and preserves the request', async () => {
		const { bindings, mfaApi, mfaFrontend } = createBindings();
		const request = new Request('https://mfa.a-square.org/api/mfa/challenges/complete?x=1', {
			method: 'POST',
			headers: {
				Host: 'mfa.a-square.org',
				'Content-Type': 'application/json',
				Cookie: 'mfa_pending=proof',
			},
			body: JSON.stringify({ code: '123456' }),
		});

		const response = await handleGatewayRequest(request, bindings);
		expect(await response.text()).toBe('mfa-api');
		expect(mfaApi.fetch).toHaveBeenCalledOnce();
		expect(mfaFrontend.fetch).not.toHaveBeenCalled();

		const forwarded = mfaApi.fetch.mock.calls[0]![0] as Request;
		expect(forwarded.method).toBe('POST');
		expect(new URL(forwarded.url).pathname).toBe('/api/mfa/challenges/complete');
		expect(new URL(forwarded.url).search).toBe('?x=1');
		expect(forwarded.headers.get('Cookie')).toBe('mfa_pending=proof');
		expect(forwarded.headers.get('Content-Type')).toBe('application/json');
		expect(await forwarded.text()).toBe(JSON.stringify({ code: '123456' }));
	});

	it('forwards MFA /api/health to the MFA API binding', async () => {
		const { bindings, mfaApi, mfaFrontend } = createBindings();
		const response = await handleGatewayRequest(
			new Request('https://mfa.a-square.org/api/health', {
				headers: { Host: 'mfa.a-square.org' },
			}),
			bindings,
		);

		expect(await response.text()).toBe('mfa-api');
		expect(mfaApi.fetch).toHaveBeenCalledOnce();
		expect(mfaFrontend.fetch).not.toHaveBeenCalled();
	});

	it('forwards api.a-square.org/machine-clients* to the Machine Identity binding', async () => {
		const { bindings, machineIdentityApi, humanIdentityApi, mfaApi } = createBindings();
		const request = new Request('https://api.a-square.org/machine-clients/authenticate', {
			method: 'POST',
			headers: {
				Host: 'api.a-square.org',
				'X-Client-Id': 'main-website-api',
				'X-Client-Secret': 'secret',
			},
		});

		const response = await handleGatewayRequest(request, bindings);
		expect(response.status).toBe(200);
		expect(await response.text()).toBe('mi-api');
		expect(machineIdentityApi.fetch).toHaveBeenCalledOnce();
		expect(humanIdentityApi.fetch).not.toHaveBeenCalled();
		expect(mfaApi.fetch).not.toHaveBeenCalled();

		const forwarded = machineIdentityApi.fetch.mock.calls[0]![0] as Request;
		expect(new URL(forwarded.url).pathname).toBe('/machine-clients/authenticate');
		expect(forwarded.headers.get('X-Client-Id')).toBe('main-website-api');
	});

	it('returns 404 for non-machine-identity paths on api.a-square.org (Tunnel owns them)', async () => {
		const { bindings, machineIdentityApi } = createBindings();
		const response = await handleGatewayRequest(
			new Request('https://api.a-square.org/health', {
				headers: { Host: 'api.a-square.org' },
			}),
			bindings,
		);
		expect(response.status).toBe(404);
		expect(machineIdentityApi.fetch).not.toHaveBeenCalled();
	});

	it('returns 404 for Tunnel-owned app host', async () => {
		const { bindings } = createBindings();

		const app = await handleGatewayRequest(
			new Request('https://app.a-square.org/', {
				headers: { Host: 'app.a-square.org' },
			}),
			bindings,
		);
		expect(app.status).toBe(404);
	});
});
