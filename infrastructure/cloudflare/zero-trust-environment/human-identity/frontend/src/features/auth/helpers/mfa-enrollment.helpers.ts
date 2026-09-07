import {
  MFA_CONTINUE_PATH,
  MFA_FRONTEND_URL,
} from "@/features/auth/config";

export function buildMfaEnrollmentUrl(enrollmentProof: string): string {
  const url = new URL(MFA_CONTINUE_PATH, MFA_FRONTEND_URL);
  url.searchParams.set("proof", enrollmentProof);
  return url.toString();
}

export function continueToMfaEnrollment(enrollmentProof: string): void {
  window.location.assign(buildMfaEnrollmentUrl(enrollmentProof));
}
