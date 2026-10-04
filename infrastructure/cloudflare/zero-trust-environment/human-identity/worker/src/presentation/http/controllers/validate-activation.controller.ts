import type { Request, Response } from 'express';
import { validateActivation } from '../../../application/activation/validate-activation.use-case';
import { isHttpsRequest, serializeActivationProofCookie } from '../../../infrastructure/http/cookies';
import { ValidateActivationToHttpResponse, validationErrorResponse } from '../responses/activation.responses';
import { validateActivationSchema } from '../schemas/activation.schema';

export async function validateActivationController(request: Request, response: Response) {
	const parsed = validateActivationSchema.safeParse(request.body);
	if (!parsed.success) {
		const error = validationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const result = await validateActivation(parsed.data.token);
	if (result.kind === 'ACTIVATION_VALID') {
		response.setHeader('Cache-Control', 'no-store');
		response.setHeader(
			'Set-Cookie',
			serializeActivationProofCookie(result.activationProof, isHttpsRequest(request)),
		);
	}

	const http = ValidateActivationToHttpResponse(result);
	response.status(http.status).json(http.body);
}
