function readEnv(name: string, fallback: string): string {
	const value = process.env[name]?.trim();
	return value && value.length > 0 ? value : fallback;
}

export function getHumanIdentityFrontendOrigin(): string {
	return readEnv('HUMAN_IDENTITY_FRONTEND_ORIGIN', 'http://localhost:3000');
}

export function getResetPasswordFormUrl(): string {
	return `${getHumanIdentityFrontendOrigin().replace(/\/+$/, '')}/reset-password`;
}

export function getForgotPasswordUrl(reason?: 'invalid'): string {
	const base = `${getHumanIdentityFrontendOrigin().replace(/\/+$/, '')}/forgot-password`;
	return reason ? `${base}?reason=${encodeURIComponent(reason)}` : base;
}

// The challenge page is served by the MFA frontend (the MFA worker has no /challenge route). In production both
// share https://mfa.a-square.org through the edge gateway; locally the frontend is :3001 and the worker :8788.
export function getMfaChallengeUrl(): string {
	const origin = readEnv('MFA_FRONTEND_ORIGIN', 'http://localhost:3001').replace(/\/+$/, '');
	return `${origin}/challenge`;
}
