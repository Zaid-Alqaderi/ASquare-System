export interface VerifyCredentialsRequest {
	email: string;
	password: string;
}

export interface ForgotPasswordRequest {
	email: string;
}

export interface ValidatePasswordResetRequest {
	token: string;
}

export interface CompletePasswordResetRequest {
	passwordResetProof: string;
	newPassword: string;
}

export interface ValidateActivationRequest {
	token: string;
}

export interface CompleteActivationRequest {
	activationProof: string;
	password: string;
}

export interface VerifyCredentialsSuccessBody {
	mfaPendingProof: string;
}
