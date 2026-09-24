import type { ValidateEnrollmentResult } from './enrollment.types';
import { requestValidateEnrollment } from '../../infrastructure/internal-api/requests/validate-enrollment.request';

export async function validateEnrollment(token: string): Promise<ValidateEnrollmentResult> {
	return requestValidateEnrollment(token);
}
