export const INTERNAL_API_URL =
  process.env.NEXT_PUBLIC_INTERNAL_API_URL?.replace(/\/$/, "") ||
  "http://127.0.0.1:8080";

export const ACTIVATION_RESEND_MS = 5 * 60 * 1000;
