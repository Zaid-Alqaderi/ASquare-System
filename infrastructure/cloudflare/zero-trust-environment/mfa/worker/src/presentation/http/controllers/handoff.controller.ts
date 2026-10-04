import type { Request, Response } from 'express';
import { acceptMfaHandoff } from '../../../application/mfa-pending/accept-handoff';
import { isHttpsRequest, serializeMfaPendingCookie } from '../../../infrastructure/http/cookies';

export async function handoffController(request: Request, response: Response) {
	const result = await acceptMfaHandoff(request.headers.authorization);
	if (!result.ok) {
		// 401 for a proof Identity rejects; a backend outage or worker-auth problem is not the caller's fault.
		const status = result.kind === 'unavailable' ? 503 : result.kind === 'worker_auth_failed' ? 502 : 401;
		response.status(status).end();
		return;
	}

	response.setHeader('Cache-Control', 'no-store');
	response.setHeader('Set-Cookie', serializeMfaPendingCookie(result.token, result.maxAgeSeconds, isHttpsRequest(request)));
	response.status(204).end();
}
