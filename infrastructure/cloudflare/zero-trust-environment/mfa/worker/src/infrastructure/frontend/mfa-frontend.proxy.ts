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

const RESPONSE_HEADER_SKIP = new Set(['connection', 'content-encoding', 'keep-alive', 'set-cookie', 'transfer-encoding']);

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
