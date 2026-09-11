export const MFA_MESSAGES = {
	invalidRequest: 'Invalid request.',
	invalidCode: 'That code could not be verified. Try again.',
	invalidProof: 'Your verification session expired. Login again.',
	invalidEnrollment: 'This MFA enrollment link is invalid or has expired.',
	serverError: 'Something went wrong on our side. Try again shortly.',
} as const;
