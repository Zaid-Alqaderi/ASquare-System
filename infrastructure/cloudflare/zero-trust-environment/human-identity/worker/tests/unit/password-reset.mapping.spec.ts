import { describe, expect, it } from 'vitest';
import {
	mapBackendCompletePasswordResetResponse,
	mapBackendForgotPasswordResponse,
	mapBackendValidatePasswordResetResponse,
} from '../../src/infrastructure/internal-api/password-reset.mapping';
import {
	CompletePasswordResetToHttpResponse,
	ForgotPasswordToHttpResponse,
} from '../../src/presentation/http/responses/password-reset.responses';

describe('mapBackendForgotPasswordResponse', () => {
	it('treats success and client errors as SUCCESS', () => {
		expect(mapBackendForgotPasswordResponse(204)).toEqual({ kind: 'SUCCESS' });
		expect(mapBackendForgotPasswordResponse(400)).toEqual({ kind: 'SUCCESS' });
		expect(mapBackendForgotPasswordResponse(500)).toEqual({ kind: 'UNAVAILABLE' });
	});
});

describe('mapBackendValidatePasswordResetResponse', () => {
	it('forwards passwordResetProof without inspecting the JWT', () => {
		expect(
			mapBackendValidatePasswordResetResponse(200, {
				result: 'PASSWORD_RESET_VALID',
				passwordResetProof: ' eyJhbGciOiJSUzI1NiJ9.payload.sig ',
			}),
		).toEqual({
			kind: 'PASSWORD_RESET_VALID',
			passwordResetProof: 'eyJhbGciOiJSUzI1NiJ9.payload.sig',
		});
	});

	it('maps invalid and expired titles', () => {
		expect(
			mapBackendValidatePasswordResetResponse(400, { title: 'identity_invalid_password_reset' }),
		).toEqual({ kind: 'INVALID_PASSWORD_RESET' });
		expect(mapBackendValidatePasswordResetResponse(410, { title: 'identity_expired' })).toEqual({
			kind: 'INVALID_PASSWORD_RESET',
		});
		expect(mapBackendValidatePasswordResetResponse(401, { title: 'identity_unauthorized' })).toEqual({
			kind: 'UNAVAILABLE',
		});
	});
});

describe('mapBackendCompletePasswordResetResponse', () => {
	it('maps success, password policy, and invalid proof separately', () => {
		expect(mapBackendCompletePasswordResetResponse(204, undefined)).toEqual({ kind: 'SUCCESS' });
		expect(mapBackendCompletePasswordResetResponse(400, { title: 'identity_invalid_request' })).toEqual({
			kind: 'PASSWORD_INVALID',
		});
		expect(
			mapBackendCompletePasswordResetResponse(400, { title: 'identity_invalid_password_reset' }),
		).toEqual({ kind: 'INVALID_PASSWORD_RESET' });
	});
});

describe('password reset HTTP envelopes', () => {
	it('returns generic forgot-password success copy', () => {
		expect(ForgotPasswordToHttpResponse({ kind: 'SUCCESS' })).toEqual({
			status: 200,
			body: {
				result: 'SUCCESS',
				message: 'If an account exists for this email, password reset instructions will be sent.',
			},
		});
	});

	it('returns TOKEN_INVALID without echoing proof details', () => {
		expect(CompletePasswordResetToHttpResponse({ kind: 'PROOF_MISSING' })).toEqual({
			status: 400,
			body: {
				result: 'TOKEN_INVALID',
				message: 'This password reset link is invalid or has expired.',
			},
		});
	});
});
