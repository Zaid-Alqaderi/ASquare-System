import type { Request, Response } from 'express';
import { getMfaFrontendOrigin } from '../config/env';

const REQUEST_HEADER_SKIP = new Set([
	'authorization',
	'connection',
	'content-length',
	'cookie',
	'host',
	'keep-alive',
	'proxy-authenticate',
	'proxy-authorization',
	'te',
	'trailer',
	'transfer-encoding',
	'upgrade',
]);

const HMR_HEADER_SKIP = new Set([
	'authorization',
	'content-length',
	'cookie',
	'host',
	'keep-alive',
	'proxy-authenticate',
	'proxy-authorization',
	'te',
	'trailer',
	'transfer-encoding',
]);

const RESPONSE_HEADER_SKIP = new Set(['connection', 'content-encoding', 'keep-alive', 'set-cookie', 'transfer-encoding']);

const MFA_FRONTEND_HMR_PATHS = new Set(['/_next/hmr', '/_next/webpack-hmr']);

export function headersForMfaFrontendProxy(requestHeaders: Request['headers']): Headers {
	const headers = new Headers();

	for (const [key, value] of Object.entries(requestHeaders)) {
		if (!value || REQUEST_HEADER_SKIP.has(key.toLowerCase())) {
			continue;
		}

		headers.set(key, Array.isArray(value) ? value.join(', ') : value);
	}

	return headers;
}

export function headersForMfaFrontendHmrProxy(requestHeaders: Headers): Headers {
	const headers = new Headers();

	requestHeaders.forEach((value, key) => {
		if (HMR_HEADER_SKIP.has(key.toLowerCase())) {
			return;
		}

		headers.set(key, value);
	});

	return headers;
}

export function isMfaFrontendHmrUpgrade(request: globalThis.Request): boolean {
	if (request.headers.get('upgrade')?.toLowerCase() !== 'websocket') {
		return false;
	}

	return MFA_FRONTEND_HMR_PATHS.has(new URL(request.url).pathname);
}

export function resolveMfaFrontendHmrUpstreamUrl(request: globalThis.Request): URL | null {
	const origin = getMfaFrontendOrigin();
	const incoming = new URL(request.url);
	const upstreamUrl = new URL(`${incoming.pathname}${incoming.search}`, `${origin}/`);

	if (upstreamUrl.origin !== new URL(origin).origin || upstreamUrl.host === incoming.host) {
		return null;
	}

	return upstreamUrl;
}

export async function proxyMfaFrontendHmr(request: globalThis.Request): Promise<globalThis.Response> {
	const upstreamUrl = resolveMfaFrontendHmrUpstreamUrl(request);
	if (!upstreamUrl) {
		return new Response(null, { status: 502 });
	}

	const headers = headersForMfaFrontendHmrProxy(request.headers);

	try {
		return await fetch(
			new Request(upstreamUrl, {
				method: request.method,
				headers,
			}),
		);
	} catch {
		return new Response(null, { status: 502 });
	}
}

function copyRequestHeaders(request: Request): Headers {
	return headersForMfaFrontendProxy(request.headers);
}

export async function proxyMfaFrontend(request: Request, response: Response): Promise<void> {
	const origin = getMfaFrontendOrigin();
	const upstreamUrl = new URL(request.originalUrl, `${origin}/`);

	if (upstreamUrl.origin !== new URL(origin).origin || upstreamUrl.host === request.get('host')) {
		response.status(502).end();
		return;
	}

	let upstream: globalThis.Response;

	try {
		upstream = await fetch(upstreamUrl, {
			method: request.method,
			headers: copyRequestHeaders(request),
			redirect: 'manual',
		});
	} catch {
		response.status(502).end();
		return;
	}

	response.status(upstream.status);
	upstream.headers.forEach((value, key) => {
		if (RESPONSE_HEADER_SKIP.has(key.toLowerCase())) {
			return;
		}

		response.setHeader(key, value);
	});
	response.send(Buffer.from(await upstream.arrayBuffer()));
}
