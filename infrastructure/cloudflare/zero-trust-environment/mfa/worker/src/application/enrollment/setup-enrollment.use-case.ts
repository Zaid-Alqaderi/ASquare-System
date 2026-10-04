import type { SetupEnrollmentResult } from './enrollment.types';
import { requestSetupEnrollment } from '../../infrastructure/internal-api/requests/setup-enrollment.request';

export async function setupEnrollment(enrollmentProof: string): Promise<SetupEnrollmentResult> {
	return requestSetupEnrollment(enrollmentProof);
}
