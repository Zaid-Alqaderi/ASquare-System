import type { Request } from 'express';
import { MFA_ENROLLMENT_PROOF_COOKIE, MFA_PENDING_PROOF } from '../config/env';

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

function cookieBase(secure: boolean, sameSite: 'Lax' | 'Strict'): string[] {
	const parts = ['HttpOnly', 'Path=/', `SameSite=${sameSite}`];
	if (secure) {
		parts.push('Secure');
	}
	return parts;
}

export function serializeMfaPendingCookie(token: string, maxAgeSeconds: number, secure: boolean): string {
	return [`${MFA_PENDING_PROOF.COOKIE_NAME}=${encodeURIComponent(token)}`, ...cookieBase(secure, 'Lax'), `Max-Age=${maxAgeSeconds}`].join('; ');
}

export function serializeClearedMfaPendingCookie(secure: boolean): string {
	return [`${MFA_PENDING_PROOF.COOKIE_NAME}=`, ...cookieBase(secure, 'Lax'), 'Max-Age=0'].join('; ');
}

export function serializeMfaEnrollmentProofCookie(token: string, secure: boolean): string {
	return [
		`${MFA_ENROLLMENT_PROOF_COOKIE.NAME}=${encodeURIComponent(token)}`,
		...cookieBase(secure, 'Lax'),
		`Max-Age=${MFA_ENROLLMENT_PROOF_COOKIE.MAX_AGE_SECONDS}`,
	].join('; ');
}

export function serializeClearedMfaEnrollmentProofCookie(secure: boolean): string {
	return [`${MFA_ENROLLMENT_PROOF_COOKIE.NAME}=`, ...cookieBase(secure, 'Lax'), 'Max-Age=0'].join('; ');
}

