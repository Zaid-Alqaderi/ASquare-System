import { MFA_ENROLLMENT_PATH, MFA_FRONTEND_URL } from "@/features/auth/config";

export function buildMfaEnrollmentUrl(token: string): string {
  const url = new URL(MFA_ENROLLMENT_PATH, MFA_FRONTEND_URL);
  url.searchParams.set("token", token);
  return url.toString();
}

export function continueToMfaEnrollment(token: string): void {
  window.location.assign(buildMfaEnrollmentUrl(token));
}
