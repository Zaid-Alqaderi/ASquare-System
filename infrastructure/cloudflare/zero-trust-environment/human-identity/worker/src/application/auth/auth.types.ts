export interface LoginCredentials {
	email: string;
	password: string;
}

export type CredentialVerificationResult = 'VALID' | 'INVALID_CREDENTIALS' | 'ACCOUNT_LOCKED' | 'ACCOUNT_INACTIVE' | 'UNAVAILABLE';

export interface AuthHttpResponse {
	status: number;
	body: {
		result: string;
		message: string;
	};
}
