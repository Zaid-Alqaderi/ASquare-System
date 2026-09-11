export const DEFAULT_LOCAL_API_BASE_URL = "http://localhost:8787";

export const API_PATHS = {
  login: "/auth/login",
  forgotPassword: "/auth/forgot-password",
  resetPassword: "/auth/reset-password",
  validateActivation: "/activation/validate",
  completeActivation: "/activation/complete",
} as const;
