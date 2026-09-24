import { z } from "zod";
import { emailSchema } from "@/features/auth/validation/shared";

export const forgotPasswordSchema = z.object({
  email: emailSchema,
});

export type ForgotPasswordFormValues = z.infer<typeof forgotPasswordSchema>;
