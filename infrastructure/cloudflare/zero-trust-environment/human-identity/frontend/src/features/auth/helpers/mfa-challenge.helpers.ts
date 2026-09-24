import {
  MFA_CHALLENGE_PATH,
  MFA_FRONTEND_URL,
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

/** MFA UI origin (local :3001; production same public host as the worker via edge). */
export function buildMfaChallengeUrl(): string {
  return new URL(MFA_CHALLENGE_PATH, MFA_FRONTEND_URL).toString();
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
  } catch {
    throw new ApiUnavailableError();
  }

  if (!response.ok) {
    throw new ApiIntegrityError();
  }

  window.location.assign(buildMfaChallengeUrl());
}
