import { SendPostJsonRequest } from './internal-api.client';
import { INTERNAL_API_CONFIG } from './internal-api.config';
import type { CompleteChallengeRequest } from './internal-api.types';

export const api = {
	mfa: {
		completeChallenge: (body: CompleteChallengeRequest) =>
			SendPostJsonRequest(INTERNAL_API_CONFIG.ROUTES.COMPLETE_CHALLENGE, body),
	},
} as const;
