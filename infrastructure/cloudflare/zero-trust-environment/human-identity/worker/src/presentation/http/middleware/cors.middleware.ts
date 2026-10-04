import type { NextFunction, Request, Response } from 'express';
import { getHumanIdentityFrontendOrigin } from '../../../infrastructure/config/env';

export function corsMiddleware(request: Request, response: Response, next: NextFunction) {
	const origin = request.headers.origin;
	const allowed = getHumanIdentityFrontendOrigin();

	if (origin === allowed) {
		response.setHeader('Access-Control-Allow-Origin', allowed);
		response.setHeader('Access-Control-Allow-Credentials', 'true');
		response.setHeader('Access-Control-Allow-Methods', 'GET, POST, OPTIONS');
		response.setHeader('Access-Control-Allow-Headers', 'Accept, Content-Type');
		response.setHeader('Access-Control-Max-Age', '86400');
		response.setHeader('Vary', 'Origin');
	}

	if (request.method === 'OPTIONS') {
		response.status(204).end();
		return;
	}

	next();
}
