import { importSPKI, jwtVerify } from 'jose';
import { getMfaPendingPublicKey, MFA_PENDING_PROOF } from '../config/env';

export type VerifiedMfaPendingProof = {
	token: string;
	expiresAt: number;
	maxAgeSeconds: number;
};

let cachedPem: string | undefined;
let cachedKey: CryptoKey | undefined;

async function getPublicKey(): Promise<CryptoKey> {
	const pem = getMfaPendingPublicKey();
	if (cachedKey && cachedPem === pem) {
		return cachedKey;
	}

	cachedKey = await importSPKI(pem, MFA_PENDING_PROOF.ALGORITHM);
	cachedPem = pem;
	return cachedKey;
}

export async function verifyMfaPendingProof(token: string, now = Math.floor(Date.now() / 1000)): Promise<VerifiedMfaPendingProof | null> {
	if (!token) {
		return null;
	}

	try {
		const { payload } = await jwtVerify(token, await getPublicKey(), {
			algorithms: [MFA_PENDING_PROOF.ALGORITHM],
			issuer: MFA_PENDING_PROOF.ISSUER,
			audience: MFA_PENDING_PROOF.AUDIENCE,
			clockTolerance: MFA_PENDING_PROOF.CLOCK_TOLERANCE_SECONDS,
		});

		if (payload.purpose !== MFA_PENDING_PROOF.PURPOSE) {
			return null;
		}

		if (typeof payload.exp !== 'number' || !Number.isFinite(payload.exp)) {
			return null;
		}

		const remainingSeconds = Math.floor(payload.exp) - now;
		if (remainingSeconds <= 0) {
			return null;
		}

		return {
			token,
			expiresAt: payload.exp,
			maxAgeSeconds: Math.min(remainingSeconds, MFA_PENDING_PROOF.MAX_COOKIE_AGE_SECONDS),
		};
	} catch {
		return null;
	}
}
