import { describe, expect, it } from 'vitest';
import {
	ACTIVATION_PROOF_COOKIE,
	PASSWORD_RESET_PROOF_COOKIE,
	readCookie,
	serializeActivationProofCookie,
	serializeClearedActivationProofCookie,
	serializeClearedPasswordResetProofCookie,
	serializePasswordResetProofCookie,
} from '../../src/infrastructure/http/cookies';

function readCookieAttribute(setCookie: string, attribute: string): string | undefined {
	const parts = setCookie.split(';').map((part) => part.trim());
	if (attribute.toLowerCase() === 'httponly') {
		return parts.some((part) => part.toLowerCase() === 'httponly') ? 'true' : undefined;
	}

	const prefix = `${attribute.toLowerCase()}=`;
	const match = parts.find((part) => part.toLowerCase().startsWith(prefix));
	return match?.slice(attribute.length + 1);
}

describe('activation proof cookie', () => {
	it('serializes an HttpOnly host-only cookie capped at 10 minutes', () => {
		const proof = 'eyJhbGciOiJSUzI1NiJ9.payload.sig';
		const setCookie = serializeActivationProofCookie(proof, true);

		expect(setCookie.startsWith(`${ACTIVATION_PROOF_COOKIE.NAME}=${encodeURIComponent(proof)}`)).toBe(true);
		expect(readCookieAttribute(setCookie, 'HttpOnly')).toBe('true');
		expect(readCookieAttribute(setCookie, 'Path')).toBe('/');
		expect(readCookieAttribute(setCookie, 'SameSite')).toBe('Strict');
		expect(readCookieAttribute(setCookie, 'Max-Age')).toBe(String(ACTIVATION_PROOF_COOKIE.MAX_AGE_SECONDS));
		expect(ACTIVATION_PROOF_COOKIE.MAX_AGE_SECONDS).toBe(600);
		expect(setCookie.toLowerCase().includes('domain=')).toBe(false);
		expect(setCookie.includes('Secure')).toBe(true);
	});

	it('omits Secure on non-HTTPS responses', () => {
		const setCookie = serializeActivationProofCookie('proof', false);
		expect(setCookie.includes('Secure')).toBe(false);
	});

	it('reads the opaque cookie value without inspecting JWT claims', () => {
		const proof = 'eyJhbGciOiJSUzI1NiJ9.payload.sig';
		expect(readCookie(`${ACTIVATION_PROOF_COOKIE.NAME}=${encodeURIComponent(proof)}; other=1`, ACTIVATION_PROOF_COOKIE.NAME)).toBe(
			proof,
		);
	});

	it('clears with matching attributes and Max-Age 0', () => {
		const setCookie = serializeClearedActivationProofCookie(true);
		expect(setCookie.startsWith(`${ACTIVATION_PROOF_COOKIE.NAME}=`)).toBe(true);
		expect(readCookieAttribute(setCookie, 'HttpOnly')).toBe('true');
		expect(readCookieAttribute(setCookie, 'Path')).toBe('/');
		expect(readCookieAttribute(setCookie, 'SameSite')).toBe('Strict');
		expect(readCookieAttribute(setCookie, 'Max-Age')).toBe('0');
		expect(setCookie.includes('Secure')).toBe(true);
	});
});

describe('password reset proof cookie', () => {
	it('serializes an HttpOnly host-only cookie capped at 10 minutes', () => {
		const proof = 'eyJhbGciOiJSUzI1NiJ9.payload.sig';
		const setCookie = serializePasswordResetProofCookie(proof, true);

		expect(setCookie.startsWith(`${PASSWORD_RESET_PROOF_COOKIE.NAME}=${encodeURIComponent(proof)}`)).toBe(true);
		expect(readCookieAttribute(setCookie, 'HttpOnly')).toBe('true');
		expect(readCookieAttribute(setCookie, 'Path')).toBe('/');
		expect(readCookieAttribute(setCookie, 'SameSite')).toBe('Strict');
		expect(readCookieAttribute(setCookie, 'Max-Age')).toBe(String(PASSWORD_RESET_PROOF_COOKIE.MAX_AGE_SECONDS));
		expect(PASSWORD_RESET_PROOF_COOKIE.MAX_AGE_SECONDS).toBe(600);
		expect(setCookie.includes('Secure')).toBe(true);
	});

	it('clears with matching attributes and Max-Age 0', () => {
		const setCookie = serializeClearedPasswordResetProofCookie(true);
		expect(setCookie.startsWith(`${PASSWORD_RESET_PROOF_COOKIE.NAME}=`)).toBe(true);
		expect(readCookieAttribute(setCookie, 'Max-Age')).toBe('0');
	});
});
