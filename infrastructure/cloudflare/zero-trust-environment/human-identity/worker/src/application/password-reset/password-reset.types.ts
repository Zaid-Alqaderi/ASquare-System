export type ValidatePasswordResetResult =
	| { kind: 'PASSWORD_RESET_VALID'; passwordResetProof: string }
	| { kind: 'INVALID_PASSWORD_RESET' }
	| { kind: 'UNAVAILABLE' };

export type CompletePasswordResetResult =
	| { kind: 'SUCCESS' }
	| { kind: 'INVALID_PASSWORD_RESET' }
	| { kind: 'PROOF_MISSING' }
	| { kind: 'PASSWORD_INVALID' }
	| { kind: 'UNAVAILABLE' };

export type ForgotPasswordResult = { kind: 'SUCCESS' } | { kind: 'UNAVAILABLE' };
