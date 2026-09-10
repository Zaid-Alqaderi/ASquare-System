import { mapApiError } from "@/features/mfa/helpers/map-api-error.helpers";
import type {
  BeginEnrollmentRequest,
  BeginEnrollmentResponse,
} from "@/features/mfa/types/enroll";
import { api } from "@/shared/lib/api";

export async function beginEnrollment(
  request: BeginEnrollmentRequest,
): Promise<BeginEnrollmentResponse> {
  try {
    return await api.mfa.beginEnrollment({
      proof: request.proof,
    });
  } catch (error) {
    return mapApiError(error);
  }
}
