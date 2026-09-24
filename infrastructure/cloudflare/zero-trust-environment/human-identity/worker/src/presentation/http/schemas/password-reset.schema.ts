import { z } from 'zod';

const ALLOWED_EMAIL_DOMAIN = 'a-square.org';
const EMAIL_MAX_LENGTH = 254;
const TOKEN_MAX_LENGTH = 2048;
const PASSWORD_MAX_LENGTH = 256;

const EMAIL_PATTERN = new RegExp(
	`^[^\\s@]+@${ALLOWED_EMAIL_DOMAIN.replace(/\./g, '\\.')}$`,
	'i',
);

export const forgotPasswordSchema = z
	.object({
		email: z
			.string()
			.trim()
			.min(1)
			.max(EMAIL_MAX_LENGTH)
			.email()
			.regex(EMAIL_PATTERN)
			.toLowerCase(),
	})
	.strict();

export const completePasswordResetSchema = z
	.object({
		newPassword: z.string().min(1).max(PASSWORD_MAX_LENGTH),
	})
	.strict();

export const validatePasswordResetQuerySchema = z
	.object({
		token: z.string().trim().min(1).max(TOKEN_MAX_LENGTH),
	})
	.strict();
