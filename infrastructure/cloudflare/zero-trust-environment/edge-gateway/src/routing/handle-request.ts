import { isSharedApiHost, PUBLIC_HOSTS, resolvePublicHost } from '../config/hosts';
import { forwardRequest } from './forward';
import {
	isMachineIdentityPath,
	selectHumanIdentityTarget,
	selectMfaTarget,
} from './path-rules';

export interface GatewayBindings {
	HUMAN_IDENTITY_FRONTEND: Fetcher;
	HUMAN_IDENTITY_API: Fetcher;
	MFA_FRONTEND: Fetcher;
	MFA_API: Fetcher;
	MACHINE_IDENTITY_API: Fetcher;
}

export async function handleGatewayRequest(request: Request, env: GatewayBindings): Promise<Response> {
	const hostHeader = request.headers.get('Host');
	const url = new URL(request.url);

	// Path-scoped on api.a-square.org: Express BFF → gateway → Machine Identity Worker.
	// Tunnel continues to own all other paths on that hostname.
	if (isSharedApiHost(hostHeader) && isMachineIdentityPath(url.pathname)) {
		return forwardRequest(env.MACHINE_IDENTITY_API, request);
	}

	const host = resolvePublicHost(hostHeader);
	if (!host) {
		return new Response('Unknown host', { status: 404 });
	}

	if (host === PUBLIC_HOSTS.mfa) {
		const target = selectMfaTarget(url.pathname);
		const worker = target === 'api' ? env.MFA_API : env.MFA_FRONTEND;
		return forwardRequest(worker, request);
	}

	if (host !== PUBLIC_HOSTS.humanIdentity) {
		return new Response('Unknown host', { status: 404 });
	}

	const target = selectHumanIdentityTarget(url.pathname);
	const worker = target === 'api' ? env.HUMAN_IDENTITY_API : env.HUMAN_IDENTITY_FRONTEND;

	return forwardRequest(worker, request);
}
