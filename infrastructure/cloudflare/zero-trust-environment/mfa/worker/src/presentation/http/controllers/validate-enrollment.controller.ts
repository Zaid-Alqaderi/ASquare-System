import type { Request, Response } from 'express';
import { validateEnrollment } from '../../../application/enrollment/validate-enrollment.use-case';
import { isHttpsRequest, serializeMfaEnrollmentProofCookie } from '../../../infrastructure/http/cookies';
import { ValidateEnrollmentToHttpResponse, validationErrorResponse } from '../responses/enrollment.responses';
import { validateEnrollmentSchema } from '../schemas/enrollment.schema';

export async function validateEnrollmentController(request: Request, response: Response) {
	const parsed = validateEnrollmentSchema.safeParse(request.body);
	if (!parsed.success) {
		const error = validationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const result = await validateEnrollment(parsed.data.token);
	if (result.kind === 'ENROLLMENT_VALID') {
		response.setHeader('Cache-Control', 'no-store');
		response.setHeader(
			'Set-Cookie',
			serializeMfaEnrollmentProofCookie(result.enrollmentProof, isHttpsRequest(request)),
		);
	}

	const http = ValidateEnrollmentToHttpResponse(result);
	response.status(http.status).json(http.body);
}
