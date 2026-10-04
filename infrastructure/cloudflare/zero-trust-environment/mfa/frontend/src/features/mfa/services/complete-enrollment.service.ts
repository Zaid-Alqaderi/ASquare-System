import { mapApiError } from "@/features/mfa/helpers/map-api-error.helpers";
import type { ConfirmEnrollmentResponse } from "@/features/mfa/types/enroll";
import { api } from "@/shared/lib/api";

export async function completeEnrollment(
  code: string,
): Promise<ConfirmEnrollmentResponse> {
  try {
    return await api.mfa.completeEnrollment({ code });
  } catch (error) {
    return mapApiError(error);
  }
}
