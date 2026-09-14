import type { Request, Response } from 'express';
import { completeChallenge } from '../../../application/mfa/complete-challenge.use-case';
import { MFA_PENDING_PROOF } from '../../../infrastructure/config/env';
import {
	isHttpsRequest,
	readCookie,
	serializeClearedMfaPendingCookie,
	serializeIdentityAccessCookie,
	serializeIdentityRefreshCookie,
} from '../../../infrastructure/http/cookies';
import {
	CompleteChallengeToHttpResponse,
	validationErrorResponse,
} from '../responses/complete-challenge.responses';
import { completeChallengeSchema } from '../schemas/complete-challenge.schema';

function resolveProof(request: Request, bodyProof: string | undefined): string {
	const cookieProof = readCookie(request.headers.cookie, MFA_PENDING_PROOF.COOKIE_NAME);
	if (cookieProof && cookieProof.length > 0) {
		return cookieProof;
	}

	return bodyProof?.trim() ?? '';
}

export async function completeChallengeController(request: Request, response: Response) {
	const parsed = completeChallengeSchema.safeParse(request.body);
	if (!parsed.success) {
		const error = validationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const proof = resolveProof(request, parsed.data.proof);
	if (!proof) {
		const http = CompleteChallengeToHttpResponse({ kind: 'PENDING_MISSING' });
		response.status(http.status).json(http.body);
		return;
	}

	const result = await completeChallenge({
		proof,
		code: parsed.data.code,
	});
	const http = CompleteChallengeToHttpResponse(result);

	if (result.kind === 'SIGNED_IN') {
		const secure = isHttpsRequest(request);
		response.append('Set-Cookie', serializeIdentityAccessCookie(result.accessToken, secure));
		response.append('Set-Cookie', serializeIdentityRefreshCookie(result.refreshToken, secure));
		response.append('Set-Cookie', serializeClearedMfaPendingCookie(secure));
	}

	response.status(http.status).json(http.body);
}
