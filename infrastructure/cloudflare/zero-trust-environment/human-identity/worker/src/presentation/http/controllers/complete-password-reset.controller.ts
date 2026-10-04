import type { Request, Response } from 'express';
import { completePasswordReset } from '../../../application/password-reset/complete-password-reset.use-case';
import {
	isHttpsRequest,
	PASSWORD_RESET_PROOF_COOKIE,
	readCookie,
	serializeClearedPasswordResetProofCookie,
} from '../../../infrastructure/http/cookies';
import {
	CompletePasswordResetToHttpResponse,
	passwordResetValidationErrorResponse,
} from '../responses/password-reset.responses';
import { completePasswordResetSchema } from '../schemas/password-reset.schema';

export async function completePasswordResetController(request: Request, response: Response) {
	const parsed = completePasswordResetSchema.safeParse(request.body);
	if (!parsed.success) {
		const error = passwordResetValidationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const passwordResetProof =
		readCookie(request.headers.cookie, PASSWORD_RESET_PROOF_COOKIE.NAME)?.trim() ?? '';
	if (passwordResetProof.length === 0) {
		const http = CompletePasswordResetToHttpResponse({ kind: 'PROOF_MISSING' });
		response.status(http.status).json(http.body);
		return;
	}

	const result = await completePasswordReset(passwordResetProof, parsed.data.newPassword);
	const http = CompletePasswordResetToHttpResponse(result);

	if (
		result.kind === 'SUCCESS' ||
		result.kind === 'INVALID_PASSWORD_RESET' ||
		result.kind === 'PROOF_MISSING'
	) {
		response.setHeader(
			'Set-Cookie',
			serializeClearedPasswordResetProofCookie(isHttpsRequest(request)),
		);
	}

	response.status(http.status).json(http.body);
}
