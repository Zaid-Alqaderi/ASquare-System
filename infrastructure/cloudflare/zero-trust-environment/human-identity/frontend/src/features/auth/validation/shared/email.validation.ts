import { z } from "zod";
import { ALLOWED_EMAIL_DOMAIN } from "@/features/auth/config";
import { EMAIL_MESSAGES } from "@/features/auth/content/email.content";

const EMAIL_PATTERN = new RegExp(
  `^[^\\s@]+@${ALLOWED_EMAIL_DOMAIN.replace(/\./g, "\\.")}$`,
  "i",
);

export const emailSchema = z
  .string()
  .trim()
  .min(1, EMAIL_MESSAGES.required)
  .regex(EMAIL_PATTERN, EMAIL_MESSAGES.invalid);
