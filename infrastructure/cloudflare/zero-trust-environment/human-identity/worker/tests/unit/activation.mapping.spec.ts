import { describe, expect, it } from 'vitest';
import {
	mapBackendCompleteActivationResponse,
	mapBackendValidateActivationResponse,
} from '../../src/infrastructure/internal-api/activation.mapping';
import {
	CompleteActivationToHttpResponse,
	ValidateActivationToHttpResponse,
} from '../../src/presentation/http/responses/activation.responses';

describe('mapBackendValidateActivationResponse', () => {
	it('forwards email and activationProof without inspecting the JWT', () => {
		expect(
			mapBackendValidateActivationResponse(200, {
				result: 'ACTIVATION_VALID',
				email: 'employee@a-square.org',
				activationProof: ' eyJhbGciOiJSUzI1NiJ9.payload.sig ',
			}),
		).toEqual({
			kind: 'ACTIVATION_VALID',
			email: 'employee@a-square.org',
			activationProof: 'eyJhbGciOiJSUzI1NiJ9.payload.sig',
		});
	});

	it('maps invalid activation titles and missing proofs as unavailable or invalid', () => {
		expect(
			mapBackendValidateActivationResponse(400, { title: 'identity_invalid_activation' }),
		).toEqual({ kind: 'INVALID_ACTIVATION' });
		expect(mapBackendValidateActivationResponse(200, { email: 'x' })).toEqual({
			kind: 'UNAVAILABLE',
		});
		expect(mapBackendValidateActivationResponse(401, { title: 'identity_unauthorized' })).toEqual({
			kind: 'UNAVAILABLE',
		});
		expect(mapBackendValidateActivationResponse(500, { title: 'identity_invalid_activation' })).toEqual({
			kind: 'UNAVAILABLE',
		});
	});
});

describe('mapBackendCompleteActivationResponse', () => {
	it('forwards mfaEnrollmentToken without inspecting the value', () => {
		expect(
			mapBackendCompleteActivationResponse(200, {
				result: 'MFA_ENROLLMENT_REQUIRED',
				mfaEnrollmentToken: ' opaque-token ',
			}),
		).toEqual({
			kind: 'MFA_ENROLLMENT_REQUIRED',
			mfaEnrollmentToken: 'opaque-token',
		});
	});

	it('rejects leaked enrollment proofs in the complete body', () => {
		expect(
			mapBackendCompleteActivationResponse(200, {
				result: 'MFA_ENROLLMENT_REQUIRED',
				mfaEnrollmentToken: 'opaque-token',
				mfaEnrollmentProof: 'jwt',
			}),
		).toEqual({ kind: 'UNAVAILABLE' });
		expect(
			mapBackendCompleteActivationResponse(200, {
				result: 'MFA_ENROLLMENT_REQUIRED',
				mfaEnrollmentToken: 'opaque-token',
				enrollmentProof: 'jwt',
			}),
		).toEqual({ kind: 'UNAVAILABLE' });
	});

	it('maps password policy failures separately from invalid activation', () => {
		expect(
			mapBackendCompleteActivationResponse(400, { title: 'identity_invalid_request' }),
		).toEqual({ kind: 'PASSWORD_INVALID' });
		expect(
			mapBackendCompleteActivationResponse(400, { title: 'identity_invalid_activation' }),
		).toEqual({ kind: 'INVALID_ACTIVATION' });
	});
});

describe('activation HTTP envelopes', () => {
	it('returns ACTIVATION_VALID with email and without the proof', () => {
		expect(
			ValidateActivationToHttpResponse({
				kind: 'ACTIVATION_VALID',
				email: 'employee@a-square.org',
				activationProof: 'proof',
			}),
		).toEqual({
			status: 200,
			body: {
				result: 'ACTIVATION_VALID',
				email: 'employee@a-square.org',
			},
		});
	});

	it('returns ACTIVATION_PROOF_MISSING without forwarding a body proof', () => {
		expect(CompleteActivationToHttpResponse({ kind: 'PROOF_MISSING' })).toEqual({
			status: 400,
			body: {
				result: 'ACTIVATION_PROOF_MISSING',
				message: 'This activation link is invalid or has expired.',
			},
		});
	});

	it('returns INVALID_ACTIVATION with the public message', () => {
		expect(ValidateActivationToHttpResponse({ kind: 'INVALID_ACTIVATION' })).toEqual({
			status: 400,
			body: {
				result: 'INVALID_ACTIVATION',
				message: 'This activation link is invalid or has expired.',
			},
		});
	});

	it('returns MFA_ENROLLMENT_REQUIRED with the enrollment token', () => {
		expect(
			CompleteActivationToHttpResponse({
				kind: 'MFA_ENROLLMENT_REQUIRED',
				mfaEnrollmentToken: 'enroll',
			}),
		).toEqual({
			status: 200,
			body: {
				result: 'MFA_ENROLLMENT_REQUIRED',
				mfaEnrollmentToken: 'enroll',
			},
		});
	});
});
