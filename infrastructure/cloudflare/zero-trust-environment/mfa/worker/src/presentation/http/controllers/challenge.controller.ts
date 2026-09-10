import type { Request, Response } from 'express';
import { readMfaPendingCookieState } from '../../../application/mfa-pending/read-pending-state';
import { getHumanIdentityLoginUrl } from '../../../infrastructure/config/env';
import { proxyMfaFrontend } from '../../../infrastructure/frontend/mfa-frontend.proxy';
import { isHttpsRequest, serializeClearedMfaPendingCookie } from '../../../infrastructure/http/cookies';

export async function challengeController(request: Request, response: Response) {
	const state = await readMfaPendingCookieState(request.headers.cookie);

	if (state.kind === 'missing') {
		response.redirect(302, getHumanIdentityLoginUrl());
		return;
	}

	if (state.kind === 'invalid') {
		response.setHeader('Set-Cookie', serializeClearedMfaPendingCookie(isHttpsRequest(request)));
		response.redirect(302, getHumanIdentityLoginUrl());
		return;
	}

	await proxyMfaFrontend(request, response);
}
