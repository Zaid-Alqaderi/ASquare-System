import { MFA_PENDING_PROOF } from '../../infrastructure/config/env';
import { readCookie } from '../../infrastructure/http/cookies';
import { verifyMfaPendingProof } from '../../infrastructure/security/mfa-pending-proof.verifier';

export async function readMfaPendingCookieState(cookieHeader: string | undefined) {
	const token = readCookie(cookieHeader, MFA_PENDING_PROOF.COOKIE_NAME);
	if (!token) {
		return { kind: 'missing' as const };
	}

	const verified = await verifyMfaPendingProof(token);
	if (!verified) {
		return { kind: 'invalid' as const };
	}

	return { kind: 'valid' as const, ...verified };
}
