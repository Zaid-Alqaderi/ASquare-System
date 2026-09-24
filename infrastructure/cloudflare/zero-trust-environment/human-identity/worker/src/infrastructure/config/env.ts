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

export function getMfaChallengeUrl(): string {
	const origin = readEnv('MFA_WORKER_ORIGIN', 'http://localhost:8788').replace(/\/+$/, '');
	return `${origin}/challenge`;
}
