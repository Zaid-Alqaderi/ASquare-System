export type BindingTarget = 'api' | 'frontend';

/** Shared mount: `/api` and `/api/*` go to the API Worker on that public host. */
export function isApiMountPath(pathname: string): boolean {
	return pathname === '/api' || pathname.startsWith('/api/');
}

/**
 * Human Identity API is mounted under `/api` on the Express Worker.
 * Everything else on human-identity.a-square.org is the frontend Worker.
 */
export function isHumanIdentityApiPath(pathname: string): boolean {
	return isApiMountPath(pathname);
}

export function selectHumanIdentityTarget(pathname: string): BindingTarget {
	return isHumanIdentityApiPath(pathname) ? 'api' : 'frontend';
}

/**
 * MFA API is mounted under `/api` on the MFA API Worker.
 * Everything else on mfa.a-square.org is the MFA frontend Worker.
 */
export function isMfaApiPath(pathname: string): boolean {
	return isApiMountPath(pathname);
}

export function selectMfaTarget(pathname: string): BindingTarget {
	return isMfaApiPath(pathname) ? 'api' : 'frontend';
}

/**
 * Machine Identity API is mounted under `/machine-clients` on the private Worker.
 * Gateway only terminates these paths on `api.a-square.org`; Tunnel owns the rest.
 */
export function isMachineIdentityPath(pathname: string): boolean {
	return pathname === '/machine-clients' || pathname.startsWith('/machine-clients/');
}
