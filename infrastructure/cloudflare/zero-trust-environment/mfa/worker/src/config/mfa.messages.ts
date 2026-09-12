export const MFA_MESSAGES = {
	invalidRequest: 'Invalid request.',
	invalidCode: 'The authentication code is incorrect.',
	invalidProof: 'Your verification session is no longer valid. Please sign in again.',
	pendingMissing: 'Your verification session is missing. Please sign in again.',
	expired: 'Your login session has expired. Please sign in again.',
	workerAuthFailed: 'The authentication service could not authenticate with the backend.',
	unavailable: 'Unable to reach the authentication service.',
	invalidEnrollment: 'This MFA enrollment link is invalid or has expired.',
	serverError: 'Something went wrong on our side. Try again shortly.',
} as const;
