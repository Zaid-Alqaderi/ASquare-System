import type { Request, Response } from 'express';
import { completeActivation } from '../../../application/activation/complete-activation.use-case';
import {
	ACTIVATION_PROOF_COOKIE,
	isHttpsRequest,
	readCookie,
	serializeClearedActivationProofCookie,
} from '../../../infrastructure/http/cookies';
import { CompleteActivationToHttpResponse, validationErrorResponse } from '../responses/activation.responses';
import { completeActivationSchema } from '../schemas/activation.schema';

export async function completeActivationController(request: Request, response: Response) {
	const parsed = completeActivationSchema.safeParse(request.body);
	if (!parsed.success) {
		const error = validationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const activationProof = readCookie(request.headers.cookie, ACTIVATION_PROOF_COOKIE.NAME)?.trim() ?? '';
	if (activationProof.length === 0) {
		const http = CompleteActivationToHttpResponse({ kind: 'PROOF_MISSING' });
		response.status(http.status).json(http.body);
		return;
	}

	const result = await completeActivation(activationProof, parsed.data.password);
	const http = CompleteActivationToHttpResponse(result);

	if (result.kind === 'MFA_ENROLLMENT_REQUIRED' || result.kind === 'INVALID_ACTIVATION') {
		response.setHeader('Set-Cookie', serializeClearedActivationProofCookie(isHttpsRequest(request)));
	}

	response.status(http.status).json(http.body);
}
