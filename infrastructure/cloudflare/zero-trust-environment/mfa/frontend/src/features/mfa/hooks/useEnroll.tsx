"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useForm } from "react-hook-form";
import { useSearchParams } from "next/navigation";
import { ENROLL_MESSAGES } from "@/features/mfa/content/enroll.content";
import { readProofParam } from "@/features/mfa/helpers/proof.helpers";
import { beginEnrollment, confirmEnrollment } from "@/features/mfa/services";
import {
  recoverySavedSchema,
  totpSchema,
  type RecoverySavedFormValues,
  type TotpFormValues,
} from "@/features/mfa/validation";

export type EnrollStep = "loading" | "setup" | "confirm" | "recovery" | "complete";

const useEnroll = () => {
  const searchParams = useSearchParams();
  const proof = useMemo(
    () => readProofParam(searchParams.get("proof")),
    [searchParams],
  );
  const [step, setStep] = useState<EnrollStep>(proof ? "loading" : "setup");
  const [setupError, setSetupError] = useState<string | null>(null);
  const [sharedSecret, setSharedSecret] = useState("");
  const [otpauthUrl, setOtpauthUrl] = useState("");
  const [challengeId, setChallengeId] = useState("");
  const [recoveryCodes, setRecoveryCodes] = useState<string[]>([]);

  const confirmForm = useForm<TotpFormValues>({
    resolver: zodResolver(totpSchema),
    defaultValues: { code: "" },
  });

  const savedForm = useForm<RecoverySavedFormValues>({
    resolver: zodResolver(recoverySavedSchema),
    defaultValues: { saved: false },
  });

  useEffect(() => {
    if (!proof) {
      return;
    }

    let cancelled = false;

    beginEnrollment({ proof }).then((response) => {
      if (cancelled) {
        return;
      }

      if (response.result === "READY") {
        setSharedSecret(response.sharedSecret);
        setOtpauthUrl(response.otpauthUrl);
        setChallengeId(response.challengeId);
        setSetupError(null);
        setStep("setup");
        return;
      }

      setSetupError(response.message || ENROLL_MESSAGES.genericError);
      setStep("setup");
    });

    return () => {
      cancelled = true;
    };
  }, [proof]);

  const continueToConfirm = useCallback(() => {
    confirmForm.clearErrors();
    setStep("confirm");
  }, [confirmForm]);

  const onConfirm = useCallback(
    async (values: TotpFormValues) => {
      if (!proof) {
        return;
      }

      confirmForm.clearErrors("root");
      const response = await confirmEnrollment({
        proof,
        challengeId,
        code: values.code,
      });

      if (response.result === "CONFIRMED") {
        setRecoveryCodes(response.recoveryCodes);
        setStep("recovery");
        return;
      }

      confirmForm.setError("root", {
        message: response.message || ENROLL_MESSAGES.genericError,
      });
      confirmForm.setValue("code", "");
    },
    [challengeId, confirmForm, proof],
  );

  const onFinish = useCallback(() => {
    setStep("complete");
  }, []);

  return {
    proof,
    step,
    setupError,
    sharedSecret,
    otpauthUrl,
    recoveryCodes,
    confirmForm,
    savedForm,
    continueToConfirm,
    onConfirm,
    onFinish,
  };
};

export default useEnroll;
