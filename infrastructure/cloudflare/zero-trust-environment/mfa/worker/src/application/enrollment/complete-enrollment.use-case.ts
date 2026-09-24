import type { CompleteEnrollmentResult } from './enrollment.types';
import { requestCompleteEnrollment } from '../../infrastructure/internal-api/requests/complete-enrollment.request';

export async function completeEnrollment(
	enrollmentProof: string,
	code: string,
): Promise<CompleteEnrollmentResult> {
	return requestCompleteEnrollment(enrollmentProof, code);
}
