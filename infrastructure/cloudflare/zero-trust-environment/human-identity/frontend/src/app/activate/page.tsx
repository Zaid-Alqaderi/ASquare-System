import { Suspense } from "react";
import { ActivateAccount } from "@/features/auth/components";
import { ACTIVATE_METADATA } from "@/shared/config";

export const metadata = ACTIVATE_METADATA;

function ActivateAccountFallback() {
  return <p className="m-0 text-sm text-muted">Loading activation form…</p>;
}

export default function ActivatePage() {
  return (
    <Suspense fallback={<ActivateAccountFallback />}>
      <ActivateAccount />
    </Suspense>
  );
}
