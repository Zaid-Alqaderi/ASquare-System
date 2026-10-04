import type { SetupEnrollmentResult } from '../../../application/enrollment/enrollment.types';
import { api } from '../internal-api';
import { mapBackendSetupEnrollmentResponse } from '../enrollment.mapping';

export async function requestSetupEnrollment(
	enrollmentProof: string,
): Promise<SetupEnrollmentResult> {
	try {
		const response = await api.mfa.setupEnrollment({ enrollmentProof });
		return mapBackendSetupEnrollmentResponse(response.status, response.body);
	} catch {
		return { kind: 'UNAVAILABLE' };
	}
}
