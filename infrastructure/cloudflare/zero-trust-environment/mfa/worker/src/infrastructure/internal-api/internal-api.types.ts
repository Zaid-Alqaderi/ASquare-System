export interface ValidatePendingProofRequest {
	mfaPendingProof: string;
}

export interface CompleteChallengeRequest {
	mfaPendingProof: string;
	code: string;
}

export interface ValidateMfaEnrollmentRequest {
	token: string;
}

export interface SetupMfaEnrollmentRequest {
	enrollmentProof: string;
}

export interface CompleteMfaEnrollmentRequest {
	enrollmentProof: string;
	code: string;
}
