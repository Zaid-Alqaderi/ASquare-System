export const PUBLIC_HOSTS = {
	app: 'app.a-square.org',
	humanIdentity: 'human-identity.a-square.org',
	mfa: 'mfa.a-square.org',
	api: 'api.a-square.org',
} as const;

export type PublicHost = (typeof PUBLIC_HOSTS)[keyof typeof PUBLIC_HOSTS];

/** Intended public hostname metadata for each private Worker (gateway owns DNS). */
export const WORKER_INTENDED_PUBLIC_HOSTNAME = {
	'asquare-human-identity-frontend': PUBLIC_HOSTS.humanIdentity,
	'asquare-human-identity-api': PUBLIC_HOSTS.humanIdentity,
	'asquare-mfa-frontend': PUBLIC_HOSTS.mfa,
	'asquare-mfa-api': PUBLIC_HOSTS.mfa,
	'asquare-machine-identity-api': PUBLIC_HOSTS.api,
} as const;

export function normalizeHost(hostHeader: string | null): string | null {
	if (!hostHeader) {
		return null;
	}

	const host = hostHeader.split(',')[0]?.trim().toLowerCase();
	if (!host) {
		return null;
	}

	const withoutPort = host.includes(':') && !host.startsWith('[') ? host.slice(0, host.indexOf(':')) : host;
	return withoutPort;
}

export function resolvePublicHost(hostHeader: string | null): PublicHost | null {
	const host = normalizeHost(hostHeader);
	if (!host) {
		return null;
	}

	for (const value of Object.values(PUBLIC_HOSTS)) {
		if (host === value) {
			return value;
		}
	}

	return null;
}
