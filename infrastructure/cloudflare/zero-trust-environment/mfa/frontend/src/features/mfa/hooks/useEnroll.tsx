"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { ENROLLMENT_ROUTE, HUMAN_IDENTITY_LOGIN_URL } from "@/features/mfa/config";
import { ENROLL_MESSAGES } from "@/features/mfa/content/enroll.content";
import {
  completeEnrollment,
  setupEnrollment,
  validateEnrollment,
} from "@/features/mfa/services";
import {
  recoverySavedSchema,
  totpSchema,
  type RecoverySavedFormValues,
  type TotpFormValues,
} from "@/features/mfa/validation";

export type EnrollStep = "loading" | "setup" | "confirm" | "recovery" | "complete";
type EnrollView = "validating" | "invalid" | "enrollment";

const useEnroll = (token?: string) => {
  const router = useRouter();
  const [view, setView] = useState<EnrollView>(token ? "validating" : "enrollment");
  const [step, setStep] = useState<EnrollStep>("loading");
  const [setupError, setSetupError] = useState<string | null>(null);
  const [sharedSecret, setSharedSecret] = useState("");
  const [otpauthUrl, setOtpauthUrl] = useState("");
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
    if (!token) {
      return;
    }

    let cancelled = false;

    void (async () => {
      const response = await validateEnrollment({ token });
      if (cancelled) {
        return;
      }

      if (response.result === "ENROLLMENT_VALID") {
        setView("enrollment");
        setStep("loading");
        router.replace(ENROLLMENT_ROUTE);
        router.refresh();
        return;
      }

      setView("invalid");
    })();

    return () => {
      cancelled = true;
    };
  }, [router, token]);

  useEffect(() => {
    if (token || view !== "enrollment") {
      return;
    }

    let cancelled = false;

    void (async () => {
      const response = await setupEnrollment();
      if (cancelled) {
        return;
      }

      if (response.result === "READY") {
        setSharedSecret(response.sharedSecret);
        setOtpauthUrl(response.otpauthUrl);
        setSetupError(null);
        setStep("setup");
        return;
      }

      setSetupError(response.message || ENROLL_MESSAGES.genericError);
      setStep("setup");
    })();

    return () => {
      cancelled = true;
    };
  }, [token, view]);

  const continueToConfirm = useCallback(() => {
    confirmForm.clearErrors();
    setStep("confirm");
  }, [confirmForm]);

  const onConfirm = useCallback(
    async (values: TotpFormValues) => {
      confirmForm.clearErrors("root");
      const response = await completeEnrollment(values.code);

      if (response.result === "CONFIRMED") {
        setRecoveryCodes(response.recoveryCodes);
        setStep("recovery");
        return;
      }

      if (
        response.result === "INVALID_PROOF" ||
        response.result === "ENROLLMENT_PROOF_MISSING"
      ) {
        setView("invalid");
        return;
      }

      confirmForm.setError("root", {
        message: response.message || ENROLL_MESSAGES.genericError,
      });
      confirmForm.setValue("code", "");
    },
    [confirmForm],
  );

  const onFinish = useCallback(() => {
    window.location.assign(HUMAN_IDENTITY_LOGIN_URL);
  }, []);

  return {
    view,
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
