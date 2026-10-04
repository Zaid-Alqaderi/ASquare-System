export type ValidateEnrollmentResult =
	| { kind: 'ENROLLMENT_VALID'; enrollmentProof: string }
	| { kind: 'INVALID_ENROLLMENT' }
	| { kind: 'UNAVAILABLE' };

export type SetupEnrollmentResult =
	| {
			kind: 'READY';
			enrollmentId: string;
			sharedSecret: string;
			challengeId: string;
			otpauthUrl: string;
	  }
	| { kind: 'INVALID_PROOF' }
	| { kind: 'UNAVAILABLE' };

export type CompleteEnrollmentResult =
	| { kind: 'CONFIRMED'; recoveryCodes: string[] }
	| { kind: 'INVALID_CODE' }
	| { kind: 'INVALID_PROOF' }
	| { kind: 'PROOF_MISSING' }
	| { kind: 'UNAVAILABLE' };
