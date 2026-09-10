import { mapApiError } from "@/features/mfa/helpers/map-api-error.helpers";
import type {
  ConfirmEnrollmentRequest,
  ConfirmEnrollmentResponse,
} from "@/features/mfa/types/enroll";
import { api } from "@/shared/lib/api";

export async function confirmEnrollment(
  request: ConfirmEnrollmentRequest,
): Promise<ConfirmEnrollmentResponse> {
  try {
    return await api.mfa.confirmEnrollment({
      proof: request.proof,
      challengeId: request.challengeId,
      code: request.code,
    });
  } catch (error) {
    return mapApiError(error);
  }
}
