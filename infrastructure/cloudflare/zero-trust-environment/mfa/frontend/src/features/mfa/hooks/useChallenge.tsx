"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useCallback, useState } from "react";
import { useForm } from "react-hook-form";
import {
  INTERNAL_API_URL,
  MAIN_FRONTEND_URL,
  SESSION_ESTABLISH_PATH,
} from "@/features/mfa/config";
import { CHALLENGE_MESSAGES } from "@/features/mfa/content/challenge.content";
import { mapApiError } from "@/features/mfa/helpers/map-api-error.helpers";
import {
  recoveryCodeSchema,
  totpSchema,
  type RecoveryCodeFormValues,
  type TotpFormValues,
} from "@/features/mfa/validation";
import type { CompleteChallengeResponse } from "@/features/mfa/types/challenge";
import { api } from "@/shared/lib/api";
import { completeChallenge } from "../services";

export type ChallengeMode = "totp" | "recovery";

function messageForResult(response: CompleteChallengeResponse): string {
  if (response.result === "SIGNED_IN") {
    return CHALLENGE_MESSAGES.successMessage;
  }

  switch (response.result) {
    case "INVALID_CODE":
      return CHALLENGE_MESSAGES.invalidCode;
    case "EXPIRED":
      return CHALLENGE_MESSAGES.expiredSession;
    case "PENDING_MISSING":
      return CHALLENGE_MESSAGES.pendingMissing;
    case "INVALID_PROOF":
      return CHALLENGE_MESSAGES.invalidProof;
    case "WORKER_AUTH_FAILED":
      return CHALLENGE_MESSAGES.workerAuthFailed;
    case "NETWORK_ERROR":
    case "UNAVAILABLE":
      return CHALLENGE_MESSAGES.unavailable;
    case "VALIDATION_ERROR":
      return response.message || CHALLENGE_MESSAGES.genericError;
    default:
      return CHALLENGE_MESSAGES.serverError;
  }
}

function shouldClearCode(result: CompleteChallengeResponse["result"]): boolean {
  return result === "INVALID_CODE";
}

function joinUrl(base: string, path: string): string {
  return `${base.replace(/\/$/, "")}${path.startsWith("/") ? path : `/${path}`}`;
}

async function establishHostSession(
  accessToken: string,
  refreshToken: string,
): Promise<boolean> {
  try {
    const response = await fetch(
      joinUrl(INTERNAL_API_URL, SESSION_ESTABLISH_PATH),
      {
        method: "POST",
        credentials: "include",
        headers: {
          Accept: "application/json",
          "Content-Type": "application/json",
          // CSRF guard (D-037): the Host rejects state-changing requests without it (400). This is a direct Host call,
          // not one of the MFA worker calls, so it does not go through the shared API client.
          "X-Requested-With": "fetch",
        },
        body: JSON.stringify({ accessToken, refreshToken }),
      },
    );
    return response.ok;
  } catch {
    return false;
  }
}

async function continueAfterSignedIn(
  accessToken: string,
  refreshToken: string,
): Promise<boolean> {
  const established = await establishHostSession(accessToken, refreshToken);
  if (!established) {
    return false;
  }

  window.location.assign(MAIN_FRONTEND_URL);
  return true;
}

const useChallenge = () => {
  const [mode, setMode] = useState<ChallengeMode>("totp");
  const [signedIn, setSignedIn] = useState(false);

  const totpForm = useForm<TotpFormValues>({
    resolver: zodResolver(totpSchema),
    defaultValues: { code: "" },
  });

  const recoveryForm = useForm<RecoveryCodeFormValues>({
    resolver: zodResolver(recoveryCodeSchema),
    defaultValues: { code: "" },
  });

  const switchMode = useCallback(
    (next: ChallengeMode) => {
      totpForm.clearErrors();
      recoveryForm.clearErrors();
      setMode(next);
    },
    [recoveryForm, totpForm],
  );

  const applyChallengeResponse = useCallback(
    async (
      response: CompleteChallengeResponse,
      form: typeof totpForm | typeof recoveryForm,
    ) => {
      if (response.result === "SIGNED_IN") {
        const established = await continueAfterSignedIn(
          response.accessToken,
          response.refreshToken,
        );
        if (!established) {
          form.setError("root", { message: CHALLENGE_MESSAGES.sessionError });
          return;
        }

        setSignedIn(true);
        return;
      }

      form.setError("root", { message: messageForResult(response) });
      if (shouldClearCode(response.result)) {
        form.setValue("code", "");
      }
    },
    [],
  );

  const onSubmitTotp = useCallback(
    async (values: TotpFormValues) => {
      totpForm.clearErrors("root");
      try {
        const response = await completeChallenge({ code: values.code });
        await applyChallengeResponse(response, totpForm);
      } catch (error) {
        await applyChallengeResponse(mapApiError(error), totpForm);
      }
    },
    [applyChallengeResponse, totpForm],
  );

  const onSubmitRecovery = useCallback(
    async (values: RecoveryCodeFormValues) => {
      recoveryForm.clearErrors("root");
      try {
        const response = await api.mfa.completeChallenge({ code: values.code });
        await applyChallengeResponse(response, recoveryForm);
      } catch (error) {
        await applyChallengeResponse(mapApiError(error), recoveryForm);
      }
    },
    [applyChallengeResponse, recoveryForm],
  );

  return {
    mode,
    signedIn,
    switchMode,
    totpForm,
    recoveryForm,
    onSubmitTotp,
    onSubmitRecovery,
  };
};

export default useChallenge;
