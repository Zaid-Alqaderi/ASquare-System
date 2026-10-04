import { describe, expect, it } from 'vitest';
import { mapBackendCompleteChallengeResponse } from '../../src/infrastructure/internal-api/complete-challenge.mapping';
import { CompleteChallengeToHttpResponse } from '../../src/presentation/http/responses/complete-challenge.responses';

describe('mapBackendCompleteChallengeResponse', () => {
	it('maps 2xx with session tokens to SIGNED_IN', () => {
		expect(
			mapBackendCompleteChallengeResponse(200, {
				sessionId: '11111111-1111-4111-8111-111111111111',
				refreshToken: 'refresh-token',
				accessToken: 'access-token',
			}),
		).toEqual({
			kind: 'SIGNED_IN',
			accessToken: 'access-token',
			refreshToken: 'refresh-token',
		});
	});

	it('maps 2xx without tokens to UNAVAILABLE', () => {
		expect(mapBackendCompleteChallengeResponse(200, {})).toEqual({ kind: 'UNAVAILABLE' });
	});

	it('maps identity_mfa_failed to INVALID_CODE', () => {
		expect(mapBackendCompleteChallengeResponse(401, { title: 'identity_mfa_failed' })).toEqual({
			kind: 'INVALID_CODE',
		});
	});

	it('maps unauthorized titles to INVALID_PROOF', () => {
		expect(mapBackendCompleteChallengeResponse(401, { title: 'identity_unauthorized' })).toEqual({
			kind: 'INVALID_PROOF',
		});
	});

	it('maps worker-auth unauthorized detail to WORKER_AUTH_FAILED', () => {
		expect(
			mapBackendCompleteChallengeResponse(401, {
				title: 'identity_unauthorized',
				detail: 'Worker authentication is required.',
			}),
		).toEqual({ kind: 'WORKER_AUTH_FAILED' });
	});

	it('maps identity_forbidden to WORKER_AUTH_FAILED', () => {
		expect(mapBackendCompleteChallengeResponse(403, { title: 'identity_forbidden' })).toEqual({
			kind: 'WORKER_AUTH_FAILED',
		});
	});

	it('maps identity_expired to EXPIRED', () => {
		expect(mapBackendCompleteChallengeResponse(401, { title: 'identity_expired' })).toEqual({
			kind: 'EXPIRED',
		});
	});

	it('maps 5xx to UNAVAILABLE', () => {
		expect(mapBackendCompleteChallengeResponse(503, {})).toEqual({ kind: 'UNAVAILABLE' });
	});
});

describe('CompleteChallengeToHttpResponse', () => {
	it('returns SIGNED_IN with session tokens for Host establish', () => {
		expect(
			CompleteChallengeToHttpResponse({
				kind: 'SIGNED_IN',
				accessToken: 'access-token',
				refreshToken: 'refresh-token',
			}),
		).toEqual({
			status: 200,
			body: {
				result: 'SIGNED_IN',
				accessToken: 'access-token',
				refreshToken: 'refresh-token',
			},
		});
	});

	it('returns INVALID_CODE with a message', () => {
		const http = CompleteChallengeToHttpResponse({ kind: 'INVALID_CODE' });
		expect(http.status).toBe(401);
		expect(http.body.result).toBe('INVALID_CODE');
		expect('message' in http.body).toBe(true);
	});

	it('returns PENDING_MISSING and WORKER_AUTH_FAILED with distinct results', () => {
		expect(CompleteChallengeToHttpResponse({ kind: 'PENDING_MISSING' }).body.result).toBe(
			'PENDING_MISSING',
		);
		expect(CompleteChallengeToHttpResponse({ kind: 'WORKER_AUTH_FAILED' }).body.result).toBe(
			'WORKER_AUTH_FAILED',
		);
		expect(CompleteChallengeToHttpResponse({ kind: 'EXPIRED' }).status).toBe(410);
	});
});
