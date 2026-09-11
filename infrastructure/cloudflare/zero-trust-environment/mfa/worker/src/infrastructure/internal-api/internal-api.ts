import { SendPostJsonRequest } from './internal-api.client';
import { INTERNAL_API_CONFIG } from './internal-api.config';
import type {
	CompleteChallengeRequest,
	CompleteMfaEnrollmentRequest,
	SetupMfaEnrollmentRequest,
	ValidateMfaEnrollmentRequest,
} from './internal-api.types';

export const api = {
	mfa: {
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
