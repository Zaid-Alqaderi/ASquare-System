/** Later replaced by the real MFA frontend origin. */
export const MFA_FRONTEND_URL =
  process.env.NEXT_PUBLIC_MFA_FRONTEND_URL ?? "http://localhost:3001";

export const MFA_CONTINUE_PATH = "/enroll";
export const MFA_CHALLENGE_PATH = "/challenge";
