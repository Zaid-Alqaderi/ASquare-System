import type { Request, Response } from 'express';
import { verifyCredentials } from '../../../application/auth/verify-credentials.use-case';
import { getMfaChallengeUrl } from '../../../infrastructure/config/env';
import { hasValidIdentityAccess } from '../../../infrastructure/host/browser-session';
import { VerifyCredentialsToHttpResponse, validationErrorResponse } from '../responses/verify-credentials.responses';
import { loginSchema } from '../schemas/login.schema';

export async function loginController(request: Request, response: Response) {
	if (await hasValidIdentityAccess(request.headers.cookie)) {
		response.status(200).json({
			result: 'ALREADY_AUTHENTICATED',
			continueUrl: getMfaChallengeUrl(),
		});
		return;
	}

	const parsed = loginSchema.safeParse(request.body);
	if (!parsed.success) {
		const error = validationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const result = await verifyCredentials(parsed.data);
	const http = VerifyCredentialsToHttpResponse(result);
	response.status(http.status).json(http.body);
}
