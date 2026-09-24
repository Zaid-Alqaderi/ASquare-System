import { z } from 'zod';

const CODE_MAX_LENGTH = 64;
const PROOF_MAX_LENGTH = 8192;

export const completeChallengeSchema = z
	.object({
		code: z.string().trim().min(1).max(CODE_MAX_LENGTH),
		proof: z.string().trim().max(PROOF_MAX_LENGTH).optional(),
	})
	.strict();
