import { describe, expect, it, vi } from 'vitest';
import type { Request, Response } from 'express';
import { validatePasswordResetController } from '../../src/presentation/http/controllers/validate-password-reset.controller';
import { PASSWORD_RESET_PROOF_COOKIE } from '../../src/infrastructure/http/cookies';

vi.mock('../../src/application/password-reset/validate-password-reset.use-case', () => ({
	validatePasswordReset: vi.fn(),
}));

import { validatePasswordReset } from '../../src/application/password-reset/validate-password-reset.use-case';

const validatePasswordResetMock = vi.mocked(validatePasswordReset);

function createResponse() {
	const headers = new Map<string, string>();
	return {
		headers,
		statusCode: 0,
		redirectUrl: undefined as string | undefined,
		setHeader(name: string, value: string) {
			headers.set(name, value);
		},
		redirect(code: number, url: string) {
			this.statusCode = code;
			this.redirectUrl = url;
			return this;
		},
	};
}

describe('validatePasswordResetController', () => {
	it('sets the proof cookie and redirects to the frontend form without the token', async () => {
		validatePasswordResetMock.mockResolvedValue({
			kind: 'PASSWORD_RESET_VALID',
			passwordResetProof: 'signed-proof',
		});
		const response = createResponse();
		await validatePasswordResetController(
			{
				query: { token: 'raw-token' },
				secure: false,
				protocol: 'http',
				get: () => undefined,
			} as unknown as Request,
			response as unknown as Response,
		);

		expect(response.statusCode).toBe(302);
		expect(response.redirectUrl).toBe('http://localhost:3000/reset-password');
		expect(response.headers.get('Set-Cookie')).toContain(`${PASSWORD_RESET_PROOF_COOKIE.NAME}=signed-proof`);
		expect(response.headers.get('Set-Cookie')).toContain('HttpOnly');
	});

	it('clears the cookie and redirects to forgot-password when validation fails', async () => {
		validatePasswordResetMock.mockResolvedValue({ kind: 'INVALID_PASSWORD_RESET' });
		const response = createResponse();
		await validatePasswordResetController(
			{
				query: { token: 'bad' },
				secure: false,
				protocol: 'http',
				get: () => undefined,
			} as unknown as Request,
			response as unknown as Response,
		);

		expect(response.statusCode).toBe(302);
		expect(response.redirectUrl).toBe('http://localhost:3000/forgot-password?reason=invalid');
		expect(response.headers.get('Set-Cookie')).toContain(`${PASSWORD_RESET_PROOF_COOKIE.NAME}=`);
		expect(response.headers.get('Set-Cookie')).toContain('Max-Age=0');
	});
});
