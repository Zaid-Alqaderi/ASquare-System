import { readBearerToken } from '../../infrastructure/http/bearer';
import { verifyMfaPendingProof } from '../../infrastructure/security/mfa-pending-proof.verifier';

export async function acceptMfaHandoff(authorization: string | undefined) {
	const token = readBearerToken(authorization);
	if (!token) {
		return { ok: false as const };
	}

	const verified = await verifyMfaPendingProof(token);
	if (!verified) {
		return { ok: false as const };
	}

	return { ok: true as const, ...verified };
}
