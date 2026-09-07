import { PASSWORD_MIN_LENGTH } from "@/features/auth/config";

export const PASSWORD_MESSAGES = {
  required: "Password is required.",
  requiredNew: "New password is required.",
  requiredConfirm: "Confirm your password.",
  mismatch: "Passwords do not match.",
  tooShort: `Password must be at least ${PASSWORD_MIN_LENGTH} characters.`,
  needsUppercase: "Password must include an uppercase letter.",
  needsLowercase: "Password must include a lowercase letter.",
  needsNumber: "Password must include a number.",
  needsSpecial: "Password must include a special character.",
} as const;
