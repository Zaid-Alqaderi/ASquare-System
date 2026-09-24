import { PUBLIC_HOSTS, resolvePublicHost } from '../config/hosts';
import { forwardRequest } from './forward';
import { selectHumanIdentityTarget, selectMfaTarget } from './path-rules';

export interface GatewayBindings {
	HUMAN_IDENTITY_FRONTEND: Fetcher;
	HUMAN_IDENTITY_API: Fetcher;
	MFA_FRONTEND: Fetcher;
	MFA_API: Fetcher;
}

export async function handleGatewayRequest(request: Request, env: GatewayBindings): Promise<Response> {
	const host = resolvePublicHost(request.headers.get('Host'));
	if (!host) {
		return new Response('Unknown host', { status: 404 });
	}

	if (host === PUBLIC_HOSTS.mfa) {
		const url = new URL(request.url);
		const target = selectMfaTarget(url.pathname);
		const worker = target === 'api' ? env.MFA_API : env.MFA_FRONTEND;
		return forwardRequest(worker, request);
	}

	if (host !== PUBLIC_HOSTS.humanIdentity) {
		return new Response('Unknown host', { status: 404 });
	}

	const url = new URL(request.url);
	const target = selectHumanIdentityTarget(url.pathname);
	const worker = target === 'api' ? env.HUMAN_IDENTITY_API : env.HUMAN_IDENTITY_FRONTEND;

	return forwardRequest(worker, request);
}
