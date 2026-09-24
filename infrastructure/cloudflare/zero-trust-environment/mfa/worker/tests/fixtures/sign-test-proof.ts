import { importPKCS8, SignJWT } from 'jose';
import { TEST_MFA_PENDING_PRIVATE_KEY_PEM } from './test-mfa-pending-proof';

type ProofOptions = {
	alg?: 'RS256' | 'HS256';
	issuer?: string;
	audience?: string;
	purpose?: string;
	expiresInSeconds?: number;
	omitExp?: boolean;
};

export async function signTestMfaPendingProof(options: ProofOptions = {}): Promise<string> {
	const now = Math.floor(Date.now() / 1000);
	const payload: Record<string, unknown> = {
		purpose: options.purpose ?? 'mfa-login',
	};

	let jwt = new SignJWT(payload).setSubject('40000000-0000-0000-0000-000000000001').setIssuedAt(now);

	if (options.issuer !== undefined) {
		jwt = jwt.setIssuer(options.issuer);
	} else {
		jwt = jwt.setIssuer('identity-backend');
	}

	if (options.audience !== undefined) {
		jwt = jwt.setAudience(options.audience);
	} else {
		jwt = jwt.setAudience('mfa-worker');
	}

	if (!options.omitExp) {
		jwt = jwt.setExpirationTime(now + (options.expiresInSeconds ?? 300));
	}

	if (options.alg === 'HS256') {
		return jwt.setProtectedHeader({ alg: 'HS256' }).sign(new TextEncoder().encode('test-hmac-secret-key-32-bytes-min'));
	}

	const key = await importPKCS8(TEST_MFA_PENDING_PRIVATE_KEY_PEM, 'RS256');
	return jwt.setProtectedHeader({ alg: 'RS256' }).sign(key);
}

export function readSetCookie(response: Response, name: string): string | undefined {
	const headers = 'getSetCookie' in response.headers ? response.headers.getSetCookie() : [response.headers.get('set-cookie') ?? ''];
	return headers.find((header) => header.toLowerCase().startsWith(`${name.toLowerCase()}=`));
}

export function readCookieAttribute(setCookie: string, attribute: string): string | undefined {
	const parts = setCookie.split(';').map((part) => part.trim());
	if (attribute.toLowerCase() === 'httponly') {
		return parts.some((part) => part.toLowerCase() === 'httponly') ? 'true' : undefined;
	}

	const prefix = `${attribute.toLowerCase()}=`;
	const match = parts.find((part) => part.toLowerCase().startsWith(prefix));
	return match?.slice(attribute.length + 1);
}
