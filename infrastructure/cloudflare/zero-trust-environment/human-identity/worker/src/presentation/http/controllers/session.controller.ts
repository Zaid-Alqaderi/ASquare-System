import type { Request, Response } from 'express';
import { getMainFrontendUrl } from '../../../infrastructure/config/env';
import { hasValidIdentityAccess } from '../../../infrastructure/host/browser-session';

export async function sessionController(request: Request, response: Response) {
	if (await hasValidIdentityAccess(request.headers.cookie)) {
		response.status(200).json({
			result: 'AUTHENTICATED',
			continueUrl: getMainFrontendUrl(),
		});
		return;
	}

	response.status(200).json({
		result: 'UNAUTHENTICATED',
	});
}
