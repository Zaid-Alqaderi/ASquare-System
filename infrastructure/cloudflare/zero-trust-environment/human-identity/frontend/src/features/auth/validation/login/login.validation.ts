import { z } from "zod";
import { PASSWORD_MESSAGES } from "@/features/auth/content/password.content";
import { emailSchema } from "@/features/auth/validation/shared";

export const loginSchema = z.object({
  email: emailSchema,
  password: z.string().min(1, PASSWORD_MESSAGES.required),
});

export type LoginFormValues = z.infer<typeof loginSchema>;
