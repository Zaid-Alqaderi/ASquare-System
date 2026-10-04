import { describe, expect, it, vi } from 'vitest';
import type { Request, Response } from 'express';
import { validateActivationController } from '../../src/presentation/http/controllers/validate-activation.controller';
import { ACTIVATION_PROOF_COOKIE } from '../../src/infrastructure/http/cookies';

vi.mock('../../src/application/activation/validate-activation.use-case', () => ({
	validateActivation: vi.fn(),
}));

import { validateActivation } from '../../src/application/activation/validate-activation.use-case';

const validateActivationMock = vi.mocked(validateActivation);

function createResponse() {
	const headers = new Map<string, string>();
	return {
		headers,
		statusCode: 0,
		body: undefined as unknown,
		setHeader(name: string, value: string) {
			headers.set(name, value);
		},
		status(code: number) {
			this.statusCode = code;
			return this;
		},
		json(payload: unknown) {
			this.body = payload;
			return this;
		},
	};
}

describe('validateActivationController', () => {
	it('sets the proof cookie and omits activationProof from the JSON body', async () => {
		validateActivationMock.mockResolvedValue({
			kind: 'ACTIVATION_VALID',
			email: 'employee@a-square.org',
			activationProof: 'signed-proof',
		});
		const response = createResponse();
		await validateActivationController(
			{
				body: { token: 'raw-token' },
				secure: false,
				protocol: 'http',
				get: () => undefined,
			} as unknown as Request,
			response as unknown as Response,
		);

		expect(response.statusCode).toBe(200);
		expect(response.body).toEqual({
			result: 'ACTIVATION_VALID',
			email: 'employee@a-square.org',
		});
		expect(response.body).not.toHaveProperty('activationProof');
		expect(response.headers.get('Set-Cookie')).toContain(`${ACTIVATION_PROOF_COOKIE.NAME}=signed-proof`);
		expect(response.headers.get('Set-Cookie')).toContain('HttpOnly');
	});

	it('does not set a cookie when .NET rejects the raw token', async () => {
		validateActivationMock.mockResolvedValue({ kind: 'INVALID_ACTIVATION' });
		const response = createResponse();
		await validateActivationController(
			{ body: { token: 'bad' }, secure: false, protocol: 'http', get: () => undefined } as unknown as Request,
			response as unknown as Response,
		);

		expect(response.statusCode).toBe(400);
		expect(response.body).toEqual({
			result: 'INVALID_ACTIVATION',
			message: 'This activation link is invalid or has expired.',
		});
		expect(response.headers.get('Set-Cookie')).toBeUndefined();
	});
});
