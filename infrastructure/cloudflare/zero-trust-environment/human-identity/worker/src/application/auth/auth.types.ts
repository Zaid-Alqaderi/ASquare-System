export interface LoginCredentials {
	email: string;
	password: string;
}

export type CredentialVerificationResult =
	| { kind: 'MFA_REQUIRED'; mfaPendingProof: string }
	| { kind: 'INVALID_CREDENTIALS' }
	| { kind: 'ACCOUNT_LOCKED' }
	| { kind: 'ACCOUNT_INACTIVE' }
	| { kind: 'UNAVAILABLE' };

export type StandardHttpResponse =
	| {
			status: 200;
			body: {
				result: 'MFA_REQUIRED';
				mfaPendingProof: string;
			};
	  }
	| {
			status: number;
			body: {
				result: string;
				message: string;
			};
	  };
