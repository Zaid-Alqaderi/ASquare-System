import { mapApiError } from "@/features/mfa/helpers/map-api-error.helpers";
import type {
  ValidateEnrollmentRequest,
  ValidateEnrollmentResponse,
} from "@/shared/lib/api/types";
import { api } from "@/shared/lib/api";

export async function validateEnrollment(
  request: ValidateEnrollmentRequest,
): Promise<ValidateEnrollmentResponse> {
  try {
    return await api.mfa.validateEnrollment({ token: request.token });
  } catch (error) {
    return mapApiError(error);
  }
}
