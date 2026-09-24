/** Public MFA Worker origin (not the private Next.js upstream). */
export const MFA_WORKER_URL =
  process.env.NEXT_PUBLIC_MFA_WORKER_URL ?? "http://localhost:8788";

/** MFA Next.js origin used for enrollment after password activation. */
export const MFA_FRONTEND_URL =
  process.env.NEXT_PUBLIC_MFA_FRONTEND_URL ?? "http://localhost:3001";

export const MFA_CONTINUE_PATH = "/enroll";
export const MFA_ENROLLMENT_PATH = "/enrollment";
export const MFA_HANDOFF_PATH = "/api/handoff";
export const MFA_CHALLENGE_PATH = "/challenge";
