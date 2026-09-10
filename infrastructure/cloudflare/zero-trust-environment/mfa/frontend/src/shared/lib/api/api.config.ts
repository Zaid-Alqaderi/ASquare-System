export const DEFAULT_LOCAL_API_BASE_URL = "http://localhost:8788";

export const API_PATHS = {
  beginEnrollment: "/mfa/enrollments/begin",
  confirmEnrollment: "/mfa/enrollments/confirm",
  completeChallenge: "/mfa/challenges/complete",
} as const;

export function isMfaMockEnabled() {
  return process.env.NEXT_PUBLIC_MFA_USE_MOCK !== "false";
}
