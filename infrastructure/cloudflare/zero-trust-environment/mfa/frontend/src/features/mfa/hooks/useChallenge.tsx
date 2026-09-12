"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useCallback, useState } from "react";
import { useForm } from "react-hook-form";
import { MAIN_FRONTEND_URL } from "@/features/mfa/config";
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

async function continueAfterSignedIn(): Promise<void> {
  // #region agent log
  fetch("http://127.0.0.1:7612/ingest/be9d3db2-169d-41f0-b156-aad4f388799a", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "X-Debug-Session-Id": "1cedc7",
    },
    body: JSON.stringify({
      sessionId: "1cedc7",
      runId: "post-fix",
      hypothesisId: "A",
      location: "useChallenge.tsx:continueAfterSignedIn",
      message: "SIGNED_IN continuation",
      data: {
        didCallEstablish: false,
        redirectedToMainFrontend: true,
      },
      timestamp: Date.now(),
    }),
  }).catch(() => {});
  // #endregion
  window.location.assign(MAIN_FRONTEND_URL);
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
        setSignedIn(true);
        void continueAfterSignedIn();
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
