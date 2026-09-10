import { describe, expect, it } from 'vitest';
import { mapBackendCompleteChallengeResponse } from '../../src/infrastructure/internal-api/complete-challenge.mapping';
import { CompleteChallengeToHttpResponse } from '../../src/presentation/http/responses/complete-challenge.responses';

describe('mapBackendCompleteChallengeResponse', () => {
	it('maps 2xx to SIGNED_IN', () => {
		expect(mapBackendCompleteChallengeResponse(200, {})).toEqual({ kind: 'SIGNED_IN' });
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

	it('maps 5xx to UNAVAILABLE', () => {
		expect(mapBackendCompleteChallengeResponse(503, {})).toEqual({ kind: 'UNAVAILABLE' });
	});
});

describe('CompleteChallengeToHttpResponse', () => {
	it('returns SIGNED_IN without a message', () => {
		expect(CompleteChallengeToHttpResponse({ kind: 'SIGNED_IN' })).toEqual({
			status: 200,
			body: { result: 'SIGNED_IN' },
		});
	});

	it('returns INVALID_CODE with a message', () => {
		const http = CompleteChallengeToHttpResponse({ kind: 'INVALID_CODE' });
		expect(http.status).toBe(401);
		expect(http.body.result).toBe('INVALID_CODE');
		expect('message' in http.body).toBe(true);
	});
});
