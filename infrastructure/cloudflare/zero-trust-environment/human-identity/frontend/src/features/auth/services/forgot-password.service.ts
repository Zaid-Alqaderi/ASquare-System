import { FORGOT_PASSWORD_MESSAGES } from "@/features/auth/content/forgot-password.content";
import type {
  ForgotPasswordRequest,
  ForgotPasswordResponse,
} from "@/features/auth/types/forgot-password";
import { api } from "@/shared/lib/api";

export async function forgotPassword(
  request: ForgotPasswordRequest,
): Promise<ForgotPasswordResponse> {
  try {
    await api.auth.forgotPassword({
      email: request.email.trim(),
    });
  } catch {
    // Always return the generic message to avoid account enumeration.
  }

  return {
    result: "SUCCESS",
    message: FORGOT_PASSWORD_MESSAGES.success,
  };
}
