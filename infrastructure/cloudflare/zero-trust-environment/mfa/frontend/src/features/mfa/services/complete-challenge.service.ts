import { mapApiError } from "@/features/mfa/helpers/map-api-error.helpers";
import type {
  CompleteChallengeRequest,
  CompleteChallengeResponse,
} from "@/features/mfa/types/challenge";
import { api } from "@/shared/lib/api";

export async function completeChallenge(
  request: CompleteChallengeRequest,
): Promise<CompleteChallengeResponse> {
  try {
    return await api.mfa.completeChallenge(
      { code: request.code },
      { sameOrigin: true },
    );
  } catch (error) {
    return mapApiError(error);
  }
}
