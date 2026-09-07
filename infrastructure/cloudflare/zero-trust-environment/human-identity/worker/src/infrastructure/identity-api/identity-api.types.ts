export interface VerifyCredentialsApiResponse {
	result:
		| 'VALID'
		| 'INVALID_CREDENTIALS'
		| 'ACCOUNT_LOCKED'
		| 'ACCOUNT_INACTIVE'
		| 'SUCCESS';
}
