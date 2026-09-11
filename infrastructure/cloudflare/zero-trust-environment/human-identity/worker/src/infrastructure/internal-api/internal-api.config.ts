export const INTERNAL_API_CONFIG = {
	get BASE_URL() {
		return process.env.BACKEND_BASE_URL;
	},
	ROUTES: {
		VERIFY_CREDENTIALS: '/internal-api/v1/auth/verify-credentials',
		FORGOT_PASSWORD: '/internal-api/v1/auth/forgot-password',
		RESET_PASSWORD: '/internal-api/v1/auth/reset-password',
		VALIDATE_ACTIVATION: '/internal-api/v1/activation/validate',
		COMPLETE_ACTIVATION: '/internal-api/v1/activation/complete',
	},
} as const;

export const IDENTITY_PROBLEM_TITLES = {
	INVALID_CREDENTIALS: 'identity_invalid_credentials',
	LOCKED: 'identity_locked',
	PENDING: 'identity_pending',
	SUSPENDED: 'identity_suspended',
	DISABLED: 'identity_disabled',
	OFFBOARDED: 'identity_offboarded',
	UNAUTHORIZED: 'identity_unauthorized',
	INVALID_ACTIVATION: 'identity_invalid_activation',
	INVALID_REQUEST: 'identity_invalid_request',
} as const;
