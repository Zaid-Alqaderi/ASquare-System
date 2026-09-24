export const DEFAULT_LOCAL_API_BASE_URL = "http://localhost:8788";

export const API_PATHS = {
  beginEnrollment: "/api/enrollment/setup",
  confirmEnrollment: "/api/enrollment/complete",
  completeChallenge: "/api/mfa/challenges/complete",
  validateEnrollment: "/api/enrollment/validate",
  setupEnrollment: "/api/enrollment/setup",
  completeEnrollment: "/api/enrollment/complete",
} as const;

export function isMfaMockEnabled() {
  return process.env.NEXT_PUBLIC_MFA_USE_MOCK !== "false";
}
