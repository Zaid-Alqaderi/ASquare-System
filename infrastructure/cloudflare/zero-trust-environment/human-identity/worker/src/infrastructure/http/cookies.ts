import type { Request } from 'express';

export const ACTIVATION_PROOF_COOKIE = {
	NAME: 'activation_proof',
	MAX_AGE_SECONDS: 600,
} as const;

export const PASSWORD_RESET_PROOF_COOKIE = {
	NAME: 'password_reset_proof',
	MAX_AGE_SECONDS: 600,
} as const;

export function isHttpsRequest(request: Request): boolean {
	return request.secure || request.protocol === 'https' || request.get('x-forwarded-proto') === 'https';
}

export function readCookie(cookieHeader: string | undefined, name: string): string | undefined {
	if (!cookieHeader) {
		return undefined;
	}

	for (const part of cookieHeader.split(';')) {
		const trimmed = part.trim();
		const separator = trimmed.indexOf('=');
		if (separator <= 0) {
			continue;
		}

		if (trimmed.slice(0, separator) !== name) {
			continue;
		}

		return decodeURIComponent(trimmed.slice(separator + 1));
	}

	return undefined;
}

function cookieBase(secure: boolean): string[] {
	const parts = ['HttpOnly', 'Path=/', 'SameSite=Strict'];
	if (secure) {
		parts.push('Secure');
	}
	return parts;
}

export function serializeActivationProofCookie(token: string, secure: boolean): string {
	return [
		`${ACTIVATION_PROOF_COOKIE.NAME}=${encodeURIComponent(token)}`,
		...cookieBase(secure),
		`Max-Age=${ACTIVATION_PROOF_COOKIE.MAX_AGE_SECONDS}`,
	].join('; ');
}

export function serializeClearedActivationProofCookie(secure: boolean): string {
	return [`${ACTIVATION_PROOF_COOKIE.NAME}=`, ...cookieBase(secure), 'Max-Age=0'].join('; ');
}

export function serializePasswordResetProofCookie(token: string, secure: boolean): string {
	return [
		`${PASSWORD_RESET_PROOF_COOKIE.NAME}=${encodeURIComponent(token)}`,
		...cookieBase(secure),
		`Max-Age=${PASSWORD_RESET_PROOF_COOKIE.MAX_AGE_SECONDS}`,
	].join('; ');
}

export function serializeClearedPasswordResetProofCookie(secure: boolean): string {
	return [`${PASSWORD_RESET_PROOF_COOKIE.NAME}=`, ...cookieBase(secure), 'Max-Age=0'].join('; ');
}
