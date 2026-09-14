import { Suspense } from "react";
import { ResetPassword } from "@/features/auth/components";
import { RESET_PASSWORD_METADATA } from "@/shared/config";

export const metadata = RESET_PASSWORD_METADATA;

export default function ResetPasswordPage() {
  return <ResetPassword />;
}
