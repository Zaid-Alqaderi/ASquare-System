export const AUTH_MESSAGES = {
	invalidRequest: 'Invalid request.',
	invalidCredentials: 'Invalid email or password.',
	accountLocked: 'This account is temporarily locked. Contact an administrator if you need help.',
	accountInactive: 'This account is not active. Complete activation or contact an administrator.',
	serverError: 'Something went wrong on our side. Try again shortly.',
	invalidActivation: 'This activation link is invalid or has expired.',
	invalidPasswordReset: 'This password reset link is invalid or has expired.',
	passwordInvalid: 'Password must be at least 12 characters.',
	forgotPasswordSuccess:
		'If an account exists for this email, password reset instructions will be sent.',
	resetPasswordSuccess: 'Your password has been updated.',
} as const;
