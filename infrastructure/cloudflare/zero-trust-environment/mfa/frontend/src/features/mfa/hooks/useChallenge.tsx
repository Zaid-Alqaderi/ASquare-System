"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useCallback, useMemo, useState } from "react";
import { useForm } from "react-hook-form";
import { useSearchParams } from "next/navigation";
import { CHALLENGE_MESSAGES } from "@/features/mfa/content/challenge.content";
import { readProofParam } from "@/features/mfa/helpers/proof.helpers";
import { completeChallenge } from "@/features/mfa/services";
import {
  recoveryCodeSchema,
  totpSchema,
  type RecoveryCodeFormValues,
  type TotpFormValues,
} from "@/features/mfa/validation";

export type ChallengeMode = "totp" | "recovery";

const useChallenge = () => {
  const searchParams = useSearchParams();
  const proof = useMemo(
    () => readProofParam(searchParams.get("proof")),
    [searchParams],
  );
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

  const onSubmitTotp = useCallback(
    async (values: TotpFormValues) => {
      totpForm.clearErrors("root");
      const response = await completeChallenge({
        proof: proof ?? "",
        code: values.code,
      });

      if (response.result === "SIGNED_IN") {
        setSignedIn(true);
        return;
      }

      totpForm.setError("root", {
        message: response.message || CHALLENGE_MESSAGES.genericError,
      });
      totpForm.setValue("code", "");
    },
    [proof, totpForm],
  );

  const onSubmitRecovery = useCallback(
    async (values: RecoveryCodeFormValues) => {
      recoveryForm.clearErrors("root");
      const response = await completeChallenge({
        proof: proof ?? "",
        code: values.code,
      });

      if (response.result === "SIGNED_IN") {
        setSignedIn(true);
        return;
      }

      recoveryForm.setError("root", {
        message: response.message || CHALLENGE_MESSAGES.genericError,
      });
    },
    [proof, recoveryForm],
  );

  return {
    proof,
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
