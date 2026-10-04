import { z } from "zod";
import { PASSWORD_MESSAGES } from "@/features/auth/content/password.content";
import {
  confirmPasswordSchema,
  createPasswordSchema,
} from "@/features/auth/validation/shared";

export const resetPasswordSchema = z
  .object({
    newPassword: createPasswordSchema(PASSWORD_MESSAGES.requiredNew),
    confirmPassword: confirmPasswordSchema,
  })
  .refine((values) => values.newPassword === values.confirmPassword, {
    message: PASSWORD_MESSAGES.mismatch,
    path: ["confirmPassword"],
  });

export type ResetPasswordFormValues = z.infer<typeof resetPasswordSchema>;
