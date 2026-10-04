import { describe, expect, it } from 'vitest';
import { mapBackendVerifyCredentialsResponse } from '../../src/infrastructure/internal-api/verify-credentials.mapping';
import { VerifyCredentialsToHttpResponse } from '../../src/presentation/http/responses/verify-credentials.responses';

describe('mapBackendVerifyCredentialsResponse', () => {
	it('forwards a non-empty mfaPendingProof without inspecting the JWT', () => {
		const mapped = mapBackendVerifyCredentialsResponse(200, {
			mfaPendingProof: ' eyJhbGciOiJSUzI1NiJ9.payload.sig ',
		});

		expect(mapped).toEqual({
			kind: 'MFA_REQUIRED',
			mfaPendingProof: 'eyJhbGciOiJSUzI1NiJ9.payload.sig',
		});
	});

	it('treats a 200 envelope without mfaPendingProof as unavailable', () => {
		expect(mapBackendVerifyCredentialsResponse(200, { employeeId: 'x' })).toEqual({
			kind: 'UNAVAILABLE',
		});
		expect(mapBackendVerifyCredentialsResponse(200, { mfaPendingProof: '  ' })).toEqual({
			kind: 'UNAVAILABLE',
		});
	});

	it('maps ProblemDetails titles', () => {
		expect(
			mapBackendVerifyCredentialsResponse(401, { title: 'identity_invalid_credentials' }),
		).toEqual({ kind: 'INVALID_CREDENTIALS' });
		expect(mapBackendVerifyCredentialsResponse(403, { title: 'identity_locked' })).toEqual({
			kind: 'ACCOUNT_LOCKED',
		});
		expect(mapBackendVerifyCredentialsResponse(403, { title: 'identity_pending' })).toEqual({
			kind: 'ACCOUNT_INACTIVE',
		});
		expect(mapBackendVerifyCredentialsResponse(403, { title: 'identity_suspended' })).toEqual({
			kind: 'ACCOUNT_INACTIVE',
		});
		expect(mapBackendVerifyCredentialsResponse(403, { title: 'identity_disabled' })).toEqual({
			kind: 'ACCOUNT_INACTIVE',
		});
		expect(mapBackendVerifyCredentialsResponse(403, { title: 'identity_offboarded' })).toEqual({
			kind: 'ACCOUNT_INACTIVE',
		});
		expect(mapBackendVerifyCredentialsResponse(401, { title: 'identity_unauthorized' })).toEqual({
			kind: 'UNAVAILABLE',
		});
		expect(mapBackendVerifyCredentialsResponse(500, { title: 'identity_invalid_credentials' })).toEqual({
			kind: 'UNAVAILABLE',
		});
	});
});

describe('VerifyCredentialsToHttpResponse', () => {
	it('returns MFA_REQUIRED with the proof string', () => {
		expect(
			VerifyCredentialsToHttpResponse({
				kind: 'MFA_REQUIRED',
				mfaPendingProof: 'proof-token',
			}),
		).toEqual({
			status: 200,
			body: {
				result: 'MFA_REQUIRED',
				mfaPendingProof: 'proof-token',
			},
		});
	});

	it('returns SERVER_ERROR for unavailable backend envelopes', () => {
		expect(VerifyCredentialsToHttpResponse({ kind: 'UNAVAILABLE' })).toEqual({
			status: 500,
			body: {
				result: 'SERVER_ERROR',
				message: 'Something went wrong on our side. Try again shortly.',
			},
		});
	});
});
