export type ValidateActivationResult =
	| { kind: 'ACTIVATION_VALID'; email: string; activationProof: string }
	| { kind: 'INVALID_ACTIVATION' }
	| { kind: 'VALIDATION_ERROR' }
	| { kind: 'UNAVAILABLE' };

export type CompleteActivationResult =
	| { kind: 'MFA_ENROLLMENT_REQUIRED'; mfaEnrollmentToken: string }
	| { kind: 'INVALID_ACTIVATION' }
	| { kind: 'PASSWORD_INVALID' }
	| { kind: 'PROOF_MISSING' }
	| { kind: 'UNAVAILABLE' };
