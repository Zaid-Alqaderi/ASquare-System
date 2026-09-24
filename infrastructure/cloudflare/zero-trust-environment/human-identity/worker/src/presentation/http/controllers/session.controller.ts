import type { Request, Response } from 'express';
import { getMfaChallengeUrl } from '../../../infrastructure/config/env';
import { hasValidIdentityAccess } from '../../../infrastructure/host/browser-session';

export async function sessionController(request: Request, response: Response) {
	if (await hasValidIdentityAccess(request.headers.cookie)) {
		response.status(200).json({
			result: 'AUTHENTICATED',
			continueUrl: getMfaChallengeUrl(),
		});
		return;
	}

	response.status(200).json({
		result: 'UNAUTHENTICATED',
	});
}
