import type { Request, Response } from 'express';
import { completeEnrollment } from '../../../application/enrollment/complete-enrollment.use-case';
import { MFA_ENROLLMENT_PROOF_COOKIE } from '../../../infrastructure/config/env';
import {
	isHttpsRequest,
	readCookie,
	serializeClearedMfaEnrollmentProofCookie,
} from '../../../infrastructure/http/cookies';
import { CompleteEnrollmentToHttpResponse, validationErrorResponse } from '../responses/enrollment.responses';
import { completeEnrollmentSchema } from '../schemas/enrollment.schema';

export async function completeEnrollmentController(request: Request, response: Response) {
	const parsed = completeEnrollmentSchema.safeParse(request.body);
	if (!parsed.success) {
		const error = validationErrorResponse();
		response.status(error.status).json(error.body);
		return;
	}

	const enrollmentProof = readCookie(request.headers.cookie, MFA_ENROLLMENT_PROOF_COOKIE.NAME)?.trim() ?? '';
	if (enrollmentProof.length === 0) {
		const http = CompleteEnrollmentToHttpResponse({ kind: 'PROOF_MISSING' });
		response.status(http.status).json(http.body);
		return;
	}

	const result = await completeEnrollment(enrollmentProof, parsed.data.code);
	const http = CompleteEnrollmentToHttpResponse(result);

	if (result.kind === 'CONFIRMED' || result.kind === 'INVALID_PROOF') {
		response.setHeader('Set-Cookie', serializeClearedMfaEnrollmentProofCookie(isHttpsRequest(request)));
	}

	response.status(http.status).json(http.body);
}
