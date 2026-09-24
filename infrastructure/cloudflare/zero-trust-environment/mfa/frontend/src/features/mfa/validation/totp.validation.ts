import { z } from "zod";
import { CHALLENGE_MESSAGES } from "@/features/mfa/content/challenge.content";

export const totpSchema = z.object({
  code: z
    .string()
    .trim()
    .min(1, CHALLENGE_MESSAGES.totpRequired)
    .regex(/^\d{6}$/, CHALLENGE_MESSAGES.totpInvalid),
});

export type TotpFormValues = z.infer<typeof totpSchema>;
