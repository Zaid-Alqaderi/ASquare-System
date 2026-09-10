import { Suspense } from "react";
import { Challenge } from "@/features/mfa/components";
import { CHALLENGE_METADATA } from "@/shared/config";

export const metadata = CHALLENGE_METADATA;

function ChallengeFallback() {
  return <p className="m-0 text-sm text-muted">Loading verification…</p>;
}

export default function ChallengePage() {
  return (
    <Suspense fallback={<ChallengeFallback />}>
      <Challenge />
    </Suspense>
  );
}
