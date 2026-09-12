export const MFA_PENDING_PROOF = {
	ISSUER: 'identity-backend',
	AUDIENCE: 'mfa-worker',
	PURPOSE: 'mfa-login',
	CLOCK_TOLERANCE_SECONDS: 30,
	MAX_COOKIE_AGE_SECONDS: 300,
	COOKIE_NAME: 'mfa_pending',
	ALGORITHM: 'RS256',
} as const;

export const MFA_ENROLLMENT_PROOF_COOKIE = {
	NAME: 'mfa_enrollment_proof',
	MAX_AGE_SECONDS: 900,
} as const;

function readEnv(name: string, fallback: string): string {
	const value = process.env[name]?.trim();
	return value && value.length > 0 ? value : fallback;
}

export function getHumanIdentityFrontendOrigin(): string {
	return readEnv('HUMAN_IDENTITY_FRONTEND_ORIGIN', 'http://localhost:3000');
}

export function getHumanIdentityLoginUrl(): string {
	return readEnv('HUMAN_IDENTITY_LOGIN_URL', 'http://localhost:3000/login');
}

export function getMfaFrontendOrigin(): string {
	return readEnv('MFA_FRONTEND_ORIGIN', 'http://localhost:3001').replace(/\/+$/, '');
}

export function getMainFrontendUrl(): string {
	return readEnv('MAIN_FRONTEND_URL', 'http://localhost:3002').replace(/\/+$/, '');
}

export function getMfaPendingPublicKey(): string {
	const value = process.env.MFA_PENDING_PUBLIC_KEY?.trim();
	if (!value) {
		throw new Error('MFA_PENDING_PUBLIC_KEY is not configured.');
	}

	return value.replace(/\\n/g, '\n');
}
