import type { ValidateEnrollmentResult } from '../../../application/enrollment/enrollment.types';
import { api } from '../internal-api';
import { mapBackendValidateEnrollmentResponse } from '../enrollment.mapping';

export async function requestValidateEnrollment(token: string): Promise<ValidateEnrollmentResult> {
	try {
		const response = await api.mfa.validateEnrollment({ token });
		return mapBackendValidateEnrollmentResponse(response.status, response.body);
	} catch {
		return { kind: 'UNAVAILABLE' };
	}
}
