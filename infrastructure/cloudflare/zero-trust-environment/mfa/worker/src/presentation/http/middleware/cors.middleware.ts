import type { NextFunction, Request, Response } from 'express';
import { getHumanIdentityFrontendOrigin } from '../../../infrastructure/config/env';

export function handoffCorsMiddleware(request: Request, response: Response, next: NextFunction) {
	const origin = request.headers.origin;
	const allowed = getHumanIdentityFrontendOrigin();

	if (origin === allowed) {
		response.setHeader('Access-Control-Allow-Origin', allowed);
		response.setHeader('Access-Control-Allow-Credentials', 'true');
		response.setHeader('Access-Control-Allow-Headers', 'Accept, Authorization');
		response.setHeader('Access-Control-Allow-Methods', 'POST, OPTIONS');
		response.setHeader('Vary', 'Origin');
	}

	if (request.method === 'OPTIONS') {
		response.status(204).end();
		return;
	}

	next();
}
