export const INTERNAL_API_CONFIG = {
	get BASE_URL() {
		return process.env.BACKEND_BASE_URL;
	},
	ROUTES: {
		AUTHENTICATE_MACHINE_CLIENT: '/internal-api/v1/machine-clients/authenticate',
	},
} as const;
