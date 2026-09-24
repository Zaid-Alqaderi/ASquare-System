import { z } from 'zod';

const TOKEN_MAX_LENGTH = 2048;
const CODE_MAX_LENGTH = 64;

export const validateEnrollmentSchema = z
	.object({
		token: z.string().trim().min(1).max(TOKEN_MAX_LENGTH),
	})
	.strict();

export const setupEnrollmentSchema = z.object({}).strict();

export const completeEnrollmentSchema = z
	.object({
		code: z.string().trim().min(1).max(CODE_MAX_LENGTH),
	})
	.strict();
