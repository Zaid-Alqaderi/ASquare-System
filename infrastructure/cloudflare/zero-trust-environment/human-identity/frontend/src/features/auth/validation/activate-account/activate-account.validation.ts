import { z } from "zod";
import { PASSWORD_MESSAGES } from "@/features/auth/content/password.content";
import {
  confirmPasswordSchema,
  passwordSchema,
} from "@/features/auth/validation/shared";

export const activateAccountSchema = z
  .object({
    password: passwordSchema,
    confirmPassword: confirmPasswordSchema,
  })
  .refine((values) => values.password === values.confirmPassword, {
    message: PASSWORD_MESSAGES.mismatch,
    path: ["confirmPassword"],
  });

export type ActivateAccountFormValues = z.infer<typeof activateAccountSchema>;
