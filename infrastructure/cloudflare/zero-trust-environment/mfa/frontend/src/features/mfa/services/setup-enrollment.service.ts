import { mapApiError } from "@/features/mfa/helpers/map-api-error.helpers";
import type { BeginEnrollmentResponse } from "@/features/mfa/types/enroll";
import { api } from "@/shared/lib/api";

export async function setupEnrollment(): Promise<BeginEnrollmentResponse> {
  try {
    return await api.mfa.setupEnrollment({});
  } catch (error) {
    return mapApiError(error);
  }
}
