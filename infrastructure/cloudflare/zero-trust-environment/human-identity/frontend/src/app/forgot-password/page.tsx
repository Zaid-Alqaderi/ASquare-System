import { ForgotPassword } from "@/features/auth/components";
import { FORGOT_PASSWORD_METADATA } from "@/shared/config";

export const metadata = FORGOT_PASSWORD_METADATA;

export default function ForgotPasswordPage() {
  return <ForgotPassword />;
}
