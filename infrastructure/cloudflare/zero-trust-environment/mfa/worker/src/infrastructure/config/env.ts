// The pending proof is an opaque value issued and checked only by the Identity backend. The worker never parses
// or verifies it; it just carries it in this cookie and asks the backend whether it is still good.
export const MFA_PENDING_PROOF = {
	MAX_COOKIE_AGE_SECONDS: 300,
	COOKIE_NAME: 'mfa_pending',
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
