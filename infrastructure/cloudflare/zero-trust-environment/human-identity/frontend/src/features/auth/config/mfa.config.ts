/** Public MFA Worker origin (not the private Next.js upstream). */
export const MFA_WORKER_URL =
  process.env.NEXT_PUBLIC_MFA_WORKER_URL ?? "http://localhost:8788";

export const MFA_CONTINUE_PATH = "/enroll";
export const MFA_HANDOFF_PATH = "/api/handoff";
export const MFA_CHALLENGE_PATH = "/challenge";
