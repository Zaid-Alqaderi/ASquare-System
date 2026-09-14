import type { Request, Response } from 'express';
import { validatePasswordReset } from '../../../application/password-reset/validate-password-reset.use-case';
import {
	getForgotPasswordUrl,
	getResetPasswordFormUrl,
} from '../../../infrastructure/config/env';
import {
	isHttpsRequest,
	serializeClearedPasswordResetProofCookie,
	serializePasswordResetProofCookie,
} from '../../../infrastructure/http/cookies';
import { validatePasswordResetQuerySchema } from '../schemas/password-reset.schema';

export async function validatePasswordResetController(request: Request, response: Response) {
	const parsed = validatePasswordResetQuerySchema.safeParse({
		token: typeof request.query.token === 'string' ? request.query.token : '',
	});

	response.setHeader('Cache-Control', 'no-store');

	if (!parsed.success) {
		response.setHeader(
			'Set-Cookie',
			serializeClearedPasswordResetProofCookie(isHttpsRequest(request)),
		);
		response.redirect(302, getForgotPasswordUrl('invalid'));
		return;
	}

	const result = await validatePasswordReset(parsed.data.token);
	if (result.kind === 'PASSWORD_RESET_VALID') {
		response.setHeader(
			'Set-Cookie',
			serializePasswordResetProofCookie(result.passwordResetProof, isHttpsRequest(request)),
		);
		response.redirect(302, getResetPasswordFormUrl());
		return;
	}

	response.setHeader(
		'Set-Cookie',
		serializeClearedPasswordResetProofCookie(isHttpsRequest(request)),
	);
	response.redirect(302, getForgotPasswordUrl('invalid'));
}
