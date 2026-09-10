export interface VerifyCredentialsRequest {
	email: string;
	password: string;
}

export interface ForgotPasswordRequest {
	email: string;
}

export interface ResetPasswordRequest {
	token: string;
	newPassword: string;
}

export interface VerifyCredentialsSuccessBody {
	mfaPendingProof: string;
}
