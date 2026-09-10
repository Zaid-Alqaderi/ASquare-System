import {
  MFA_CHALLENGE_PATH,
  MFA_WORKER_URL,
  MFA_HANDOFF_PATH,
} from "@/features/auth/config";
import {
  ApiIntegrityError,
  ApiUnavailableError,
} from "@/shared/lib/api/errors";

export function buildMfaHandoffUrl(): string {
  return new URL(MFA_HANDOFF_PATH, MFA_WORKER_URL).toString();
}

export function buildMfaChallengeUrl(): string {
  return new URL(MFA_CHALLENGE_PATH, MFA_WORKER_URL).toString();
}

export function buildMfaHandoffRequest(mfaPendingProof: string): Request {
  return new Request(buildMfaHandoffUrl(), {
    method: "POST",
    headers: {
      Accept: "application/json",
      Authorization: `Bearer ${mfaPendingProof}`,
    },
    cache: "no-store",
    credentials: "include",
  });
}

export async function continueToMfaChallenge(
  mfaPendingProof: string,
): Promise<void> {
  let response: Response;

  try {
    response = await fetch(buildMfaHandoffRequest(mfaPendingProof));
    console.log("continueToMfaChallenge response", response);
  } catch {
    throw new ApiUnavailableError();
  }

  if (!response.ok) {
    throw new ApiIntegrityError();
  }

  window.location.assign(buildMfaChallengeUrl());
}
