export const DEFAULT_LOCAL_API_BASE_URL = "http://localhost:8787";

export const API_PATHS = {
  login: "/api/auth/login",
  session: "/api/auth/session",
  forgotPassword: "/api/auth/forgot-password",
  resetPassword: "/api/reset-password/complete",
  validateActivation: "/api/activation/validate",
  completeActivation: "/api/activation/complete",
} as const;
