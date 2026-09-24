import type { Request, Response } from 'express';
import { forgotPassword } from '../../../application/password-reset/forgot-password.use-case';
import {
	ForgotPasswordToHttpResponse,
	passwordResetValidationErrorResponse,
} from '../responses/password-reset.responses';
import { forgotPasswordSchema } from '../schemas/password-reset.schema';

export async function forgotPasswordController(request: Request, response: Response) {
	const parsed = forgotPasswordSchema.safeParse(request.body);
	if (!parsed.success) {
		const error = passwordResetValidationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const result = await forgotPassword(parsed.data.email);
	// Always return the generic success envelope to avoid account enumeration.
	const http =
		result.kind === 'UNAVAILABLE'
			? ForgotPasswordToHttpResponse({ kind: 'SUCCESS' })
			: ForgotPasswordToHttpResponse(result);
	response.status(http.status).json(http.body);
}
