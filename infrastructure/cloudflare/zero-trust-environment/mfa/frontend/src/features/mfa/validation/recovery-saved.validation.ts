import { z } from "zod";
import { ENROLL_MESSAGES } from "@/features/mfa/content/enroll.content";

export const recoverySavedSchema = z.object({
  saved: z.boolean().refine((value) => value === true, {
    message: ENROLL_MESSAGES.savedRequired,
  }),
});

export type RecoverySavedFormValues = z.infer<typeof recoverySavedSchema>;
