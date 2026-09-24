import type { Request, Response } from 'express';
import { sendMachineClientAuthenticateRequest } from '../../../infrastructure/internal-api/internal-api.client';

function readHeader(request: Request, name: string): string | undefined {
	const value = request.headers[name];
	if (typeof value === 'string') {
		const trimmed = value.trim();
		return trimmed.length > 0 ? trimmed : undefined;
	}

	return undefined;
}

export async function authenticateMachineClientController(request: Request, response: Response) {
	const clientId = readHeader(request, 'x-client-id');
	const clientSecret = readHeader(request, 'x-client-secret');

	if (!clientId || !clientSecret) {
		response.status(401).json({
			status: 401,
			title: 'identity_unauthorized',
			detail: 'X-Client-Id and X-Client-Secret headers are required.',
		});
		return;
	}

	const result = await sendMachineClientAuthenticateRequest(clientId, clientSecret);
	response.status(result.status).json(result.body);
}
