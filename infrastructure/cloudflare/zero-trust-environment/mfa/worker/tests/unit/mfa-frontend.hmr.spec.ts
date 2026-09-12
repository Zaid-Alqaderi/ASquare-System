import { describe, expect, it } from 'vitest';
import {
	headersForMfaFrontendHmrProxy,
	isMfaFrontendHmrUpgrade,
	resolveMfaFrontendHmrUpstreamUrl,
} from '../../src/infrastructure/frontend/mfa-frontend.proxy';

function hmrRequest(url: string, headers?: HeadersInit): Request {
	return new Request(url, {
		headers: {
			Upgrade: 'websocket',
			Connection: 'Upgrade',
			'Sec-WebSocket-Key': 'dGhlIHNhbXBsZSBub25jZQ==',
			'Sec-WebSocket-Version': '13',
			...headers,
		},
	});
}

describe('isMfaFrontendHmrUpgrade', () => {
	it('accepts Next Turbopack and webpack HMR upgrades', () => {
		expect(isMfaFrontendHmrUpgrade(hmrRequest('https://localhost:8788/_next/hmr?id=abc'))).toBe(true);
		expect(isMfaFrontendHmrUpgrade(hmrRequest('https://localhost:8788/_next/webpack-hmr'))).toBe(true);
	});

	it('rejects ordinary HTTP and other websocket paths', () => {
		expect(isMfaFrontendHmrUpgrade(new Request('https://localhost:8788/_next/hmr'))).toBe(false);
		expect(isMfaFrontendHmrUpgrade(hmrRequest('https://localhost:8788/_next/static/chunks/main.js'))).toBe(false);
		expect(isMfaFrontendHmrUpgrade(hmrRequest('https://localhost:8788/challenge'))).toBe(false);
	});
});

describe('headersForMfaFrontendHmrProxy', () => {
	it('keeps the websocket handshake and strips cookies', () => {
		const headers = headersForMfaFrontendHmrProxy(
			hmrRequest('https://localhost:8788/_next/hmr', {
				Cookie: 'mfa_pending=secret',
				Authorization: 'Bearer secret',
				Origin: 'http://localhost:8788',
				Host: 'localhost:8788',
			}).headers,
		);

		expect(headers.get('upgrade')).toBe('websocket');
		expect(headers.get('connection')).toBe('Upgrade');
		expect(headers.get('sec-websocket-key')).toBe('dGhlIHNhbXBsZSBub25jZQ==');
		expect(headers.get('origin')).toBe('http://localhost:8788');
		expect(headers.get('cookie')).toBeNull();
		expect(headers.get('authorization')).toBeNull();
		expect(headers.get('host')).toBeNull();
	});
});

describe('resolveMfaFrontendHmrUpstreamUrl', () => {
	it('forwards the HMR path and query to the configured frontend origin', () => {
		const upstream = resolveMfaFrontendHmrUpstreamUrl(hmrRequest('https://localhost:8788/_next/hmr?id=abc'));

		expect(upstream?.href).toBe('http://127.0.0.1:18788/_next/hmr?id=abc');
	});

	it('rejects a loop back to the worker host', () => {
		expect(resolveMfaFrontendHmrUpstreamUrl(hmrRequest('http://127.0.0.1:18788/_next/hmr'))).toBeNull();
	});
});
