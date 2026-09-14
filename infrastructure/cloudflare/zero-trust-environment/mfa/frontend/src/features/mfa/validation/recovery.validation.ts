import { z } from "zod";
import { CHALLENGE_MESSAGES } from "@/features/mfa/content/challenge.content";

export const recoveryCodeSchema = z.object({
  code: z
    .string()
    .trim()
    .min(1, CHALLENGE_MESSAGES.recoveryRequired)
    .transform((value) => value.replace(/\s/g, "").toUpperCase())
    .pipe(
      z.string().regex(/^[A-Z0-9_-]{10}$/, CHALLENGE_MESSAGES.recoveryInvalid),
    ),
});

export type RecoveryCodeFormValues = z.infer<typeof recoveryCodeSchema>;
