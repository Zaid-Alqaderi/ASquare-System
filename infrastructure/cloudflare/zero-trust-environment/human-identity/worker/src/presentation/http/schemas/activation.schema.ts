import { z } from 'zod';

const TOKEN_MAX_LENGTH = 2048;
const PASSWORD_MAX_LENGTH = 256;

export const validateActivationSchema = z
	.object({
		token: z.string().trim().min(1).max(TOKEN_MAX_LENGTH),
	})
	.strict();

export const completeActivationSchema = z
	.object({
		password: z.string().min(1).max(PASSWORD_MAX_LENGTH),
	})
	.strict();
