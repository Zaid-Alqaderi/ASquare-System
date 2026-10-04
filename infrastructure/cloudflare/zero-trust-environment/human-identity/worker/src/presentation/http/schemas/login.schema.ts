import { z } from 'zod';

const ALLOWED_EMAIL_DOMAIN = 'a-square.org';
const EMAIL_MAX_LENGTH = 254;
const PASSWORD_MAX_LENGTH = 256;

const EMAIL_PATTERN = new RegExp(
	`^[^\\s@]+@${ALLOWED_EMAIL_DOMAIN.replace(/\./g, '\\.')}$`,
	'i',
);

export const loginSchema = z
	.object({
		email: z
			.string()
			.trim()
			.min(1)
			.max(EMAIL_MAX_LENGTH)
			.email()
			.regex(EMAIL_PATTERN)
			.toLowerCase(),
		password: z.string().min(1).max(PASSWORD_MAX_LENGTH),
	})
	.strict();
