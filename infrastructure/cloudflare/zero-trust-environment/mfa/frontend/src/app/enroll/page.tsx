import { Suspense } from "react";
import { Enroll } from "@/features/mfa/components";
import { ENROLL_METADATA } from "@/shared/config";

export const metadata = ENROLL_METADATA;

function EnrollFallback() {
  return <p className="m-0 text-sm text-muted">Loading authenticator setup…</p>;
}

export default function EnrollPage() {
  return (
    <Suspense fallback={<EnrollFallback />}>
      <Enroll />
    </Suspense>
  );
}
