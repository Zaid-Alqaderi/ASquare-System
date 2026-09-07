import type { Request, Response } from 'express';
import { verifyCredentials } from '../../../application/auth/verify-credentials.use-case';
import { toAuthHttpResponse, validationErrorResponse } from '../responses/login.responses';
import { loginSchema } from '../schemas/login.schema';

export async function loginController(request: Request, response: Response) {
	const parsed = loginSchema.safeParse(request.body);

	if (!parsed.success) {
		const error = validationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const result = await verifyCredentials(parsed.data);
	const http = toAuthHttpResponse(result);
	response.status(http.status).json(http.body);
}
