import { MFA_CHALLENGE_PATH, MFA_FRONTEND_URL } from "@/features/auth/config";

export function buildMfaChallengeUrl(mfaPendingProof: string): string {
  const url = new URL(MFA_CHALLENGE_PATH, MFA_FRONTEND_URL);
  url.searchParams.set("proof", mfaPendingProof);
  return url.toString();
}

export function continueToMfaChallenge(mfaPendingProof: string): void {
  window.location.assign(buildMfaChallengeUrl(mfaPendingProof));
}
