import { MFA_PENDING_PROOF } from '../../infrastructure/config/env';
import { readCookie } from '../../infrastructure/http/cookies';
import { checkPendingProof } from './pending-proof';

export async function readMfaPendingCookieState(cookieHeader: string | undefined) {
	const token = readCookie(cookieHeader, MFA_PENDING_PROOF.COOKIE_NAME);
	if (!token) {
		return { kind: 'missing' as const };
	}

	const checked = await checkPendingProof(token);
	if (checked.kind === 'valid') {
		return { kind: 'valid' as const, token: checked.token, maxAgeSeconds: checked.maxAgeSeconds };
	}

	return { kind: checked.kind === 'unavailable' ? ('unavailable' as const) : ('invalid' as const) };
}
