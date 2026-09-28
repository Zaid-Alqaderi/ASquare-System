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

// Where a visitor who already holds a valid session is sent from login: straight into the app, skipping both the login
// form and the MFA challenge. Locally the main frontend is :3002.
export function getMainFrontendUrl(): string {
	return readEnv('MAIN_FRONTEND_URL', 'http://localhost:3002').replace(/\/+$/, '');
}
