import { readBearerToken } from '../../infrastructure/http/bearer';
import { checkPendingProof } from './pending-proof';

export async function acceptMfaHandoff(authorization: string | undefined) {
	const token = readBearerToken(authorization);
	if (!token) {
		return { ok: false as const, kind: 'invalid' as const };
	}

	const checked = await checkPendingProof(token);
	if (checked.kind !== 'valid') {
		return { ok: false as const, kind: checked.kind };
	}

	return { ok: true as const, token: checked.token, maxAgeSeconds: checked.maxAgeSeconds };
}
