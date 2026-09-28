export const HUMAN_IDENTITY_LOGIN_URL =
  process.env.NEXT_PUBLIC_HUMAN_IDENTITY_FRONTEND_URL ??
  "http://localhost:3000/login";

export const MAIN_FRONTEND_URL =
  process.env.NEXT_PUBLIC_MAIN_FRONTEND_URL ?? "http://localhost:3002";

export const INTERNAL_API_URL =
  process.env.NEXT_PUBLIC_INTERNAL_API_URL ?? "http://localhost:8080";

export const SESSION_ESTABLISH_PATH = "/api/v1/session/establish";
export const SESSION_ME_PATH = "/api/v1/me";
