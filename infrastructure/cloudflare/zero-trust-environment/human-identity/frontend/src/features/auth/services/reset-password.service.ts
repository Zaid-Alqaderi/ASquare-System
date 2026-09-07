import { mapApiError } from "@/features/auth/helpers/map-api-error.helpers";
import type {
  ResetPasswordRequest,
  ResetPasswordResponse,
} from "@/features/auth/types/reset-password";
import { api } from "@/shared/lib/api";

export async function resetPassword(
  request: ResetPasswordRequest,
): Promise<ResetPasswordResponse> {
  try {
    return await api.auth.resetPassword({
      token: request.token,
      newPassword: request.newPassword,
    });
  } catch (error) {
    return mapApiError(error);
  }
}
