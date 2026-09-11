import type { Request, Response } from 'express';
import { setupEnrollment } from '../../../application/enrollment/setup-enrollment.use-case';
import { MFA_ENROLLMENT_PROOF_COOKIE } from '../../../infrastructure/config/env';
import { readCookie } from '../../../infrastructure/http/cookies';
import { SetupEnrollmentToHttpResponse, validationErrorResponse } from '../responses/enrollment.responses';
import { setupEnrollmentSchema } from '../schemas/enrollment.schema';

export async function setupEnrollmentController(request: Request, response: Response) {
	const parsed = setupEnrollmentSchema.safeParse(request.body ?? {});
	if (!parsed.success) {
		const error = validationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const enrollmentProof = readCookie(request.headers.cookie, MFA_ENROLLMENT_PROOF_COOKIE.NAME)?.trim() ?? '';
	if (enrollmentProof.length === 0) {
		const http = SetupEnrollmentToHttpResponse({ kind: 'INVALID_PROOF' });
		response.status(http.status).json(http.body);
		return;
	}

	const result = await setupEnrollment(enrollmentProof);
	const http = SetupEnrollmentToHttpResponse(result);
	response.status(http.status).json(http.body);
}
