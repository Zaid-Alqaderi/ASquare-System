import { SendPostJsonRequest } from './internal-api.client';
import { INTERNAL_API_CONFIG } from './internal-api.config';
import type {
	CompleteChallengeRequest,
	CompleteMfaEnrollmentRequest,
	SetupMfaEnrollmentRequest,
	ValidateMfaEnrollmentRequest,
	ValidatePendingProofRequest,
} from './internal-api.types';

export const api = {
	mfa: {
		validatePendingProof: (body: ValidatePendingProofRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.VALIDATE_PENDING_PROOF, body),
		completeChallenge: (body: CompleteChallengeRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.COMPLETE_CHALLENGE, body),
		validateEnrollment: (body: ValidateMfaEnrollmentRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.VALIDATE_ENROLLMENT, body),
		setupEnrollment: (body: SetupMfaEnrollmentRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.SETUP_ENROLLMENT, body),
		completeEnrollment: (body: CompleteMfaEnrollmentRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.COMPLETE_ENROLLMENT, body),
	},
} as const;
