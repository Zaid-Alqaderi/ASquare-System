import { z } from "zod";
import { PASSWORD_MIN_LENGTH } from "@/features/auth/config";
import { PASSWORD_MESSAGES } from "@/features/auth/content/password.content";

const UPPERCASE_PATTERN = /[A-Z]/;
const LOWERCASE_PATTERN = /[a-z]/;
const NUMBER_PATTERN = /[0-9]/;
const SPECIAL_PATTERN = /[^A-Za-z0-9]/;

export function createPasswordSchema(
  requiredMessage: string = PASSWORD_MESSAGES.required,
) {
  return z
    .string()
    .min(1, requiredMessage)
    .min(PASSWORD_MIN_LENGTH, PASSWORD_MESSAGES.tooShort)
    .regex(UPPERCASE_PATTERN, PASSWORD_MESSAGES.needsUppercase)
    .regex(LOWERCASE_PATTERN, PASSWORD_MESSAGES.needsLowercase)
    .regex(NUMBER_PATTERN, PASSWORD_MESSAGES.needsNumber)
    .regex(SPECIAL_PATTERN, PASSWORD_MESSAGES.needsSpecial);
}

export const passwordSchema = createPasswordSchema();

export const confirmPasswordSchema = z
  .string()
  .min(1, PASSWORD_MESSAGES.requiredConfirm);
