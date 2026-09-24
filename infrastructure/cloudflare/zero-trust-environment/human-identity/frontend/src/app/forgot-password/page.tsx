import { Suspense } from "react";
import { ForgotPassword } from "@/features/auth/components";
import { FORGOT_PASSWORD_METADATA } from "@/shared/config";

export const metadata = FORGOT_PASSWORD_METADATA;

function ForgotPasswordFallback() {
  return <p className="m-0 text-sm text-muted">Loading…</p>;
}

export default function ForgotPasswordPage() {
  return (
    <Suspense fallback={<ForgotPasswordFallback />}>
      <ForgotPassword />
    </Suspense>
  );
}
