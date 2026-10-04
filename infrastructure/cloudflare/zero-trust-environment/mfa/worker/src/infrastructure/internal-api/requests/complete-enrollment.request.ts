import type { CompleteEnrollmentResult } from '../../../application/enrollment/enrollment.types';
import { api } from '../internal-api';
import { mapBackendCompleteEnrollmentResponse } from '../enrollment.mapping';

export async function requestCompleteEnrollment(
	enrollmentProof: string,
	code: string,
): Promise<CompleteEnrollmentResult> {
	try {
		const response = await api.mfa.completeEnrollment({ enrollmentProof, code });
		return mapBackendCompleteEnrollmentResponse(response.status, response.body);
	} catch {
		return { kind: 'UNAVAILABLE' };
	}
}
