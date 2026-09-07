import { Suspense } from "react";
import { ResetPassword } from "@/features/auth/components";
import { RESET_PASSWORD_METADATA } from "@/shared/config";

export const metadata = RESET_PASSWORD_METADATA;

function ResetPasswordFallback() {
  return <p className="m-0 text-sm text-muted">Loading reset form…</p>;
}

export default function ResetPasswordPage() {
  return (
    <Suspense fallback={<ResetPasswordFallback />}>
      <ResetPassword />
    </Suspense>
  );
}
