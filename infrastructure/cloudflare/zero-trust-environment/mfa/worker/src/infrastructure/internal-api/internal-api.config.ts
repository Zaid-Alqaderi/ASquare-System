export const INTERNAL_API_CONFIG = {
	get BASE_URL() {
		return process.env.BACKEND_BASE_URL;
	},
	ROUTES: {
		COMPLETE_CHALLENGE: '/internal-api/v1/mfa/challenges/complete',
		VALIDATE_ENROLLMENT: '/internal-api/v1/mfa/enrollment/validate',
		SETUP_ENROLLMENT: '/internal-api/v1/mfa/enrollment/setup',
		COMPLETE_ENROLLMENT: '/internal-api/v1/mfa/enrollment/complete',
	},
} as const;

export const IDENTITY_PROBLEM_TITLES = {
	MFA_FAILED: 'identity_mfa_failed',
	INVALID_REQUEST: 'identity_invalid_request',
	INVALID_CREDENTIALS: 'identity_invalid_credentials',
	UNAUTHORIZED: 'identity_unauthorized',
	INVALID_ENROLLMENT: 'identity_invalid_enrollment',
} as const;
