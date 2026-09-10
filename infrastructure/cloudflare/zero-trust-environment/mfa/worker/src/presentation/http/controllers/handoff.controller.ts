import type { Request, Response } from 'express';
import { acceptMfaHandoff } from '../../../application/mfa-pending/accept-handoff';
import { isHttpsRequest, serializeMfaPendingCookie } from '../../../infrastructure/http/cookies';

export async function handoffController(request: Request, response: Response) {
	const result = await acceptMfaHandoff(request.headers.authorization);
	if (!result.ok) {
		response.status(401).end();
		return;
	}

	response.setHeader('Cache-Control', 'no-store');
	response.setHeader('Set-Cookie', serializeMfaPendingCookie(result.token, result.maxAgeSeconds, isHttpsRequest(request)));
	response.status(204).end();
}
