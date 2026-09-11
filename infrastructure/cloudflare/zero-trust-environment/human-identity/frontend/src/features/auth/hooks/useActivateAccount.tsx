"use client";

import { useRouter } from "next/navigation";
import { zodResolver } from "@hookform/resolvers/zod";
import { useCallback, useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { ACTIVATE_ACCOUNT_ROUTE } from "@/features/auth/config";
import { TRANSPORT_MESSAGES } from "@/features/auth/content/transport.content";
import { continueToMfaEnrollment } from "@/features/auth/helpers";
import {
  completeActivation,
  validateActivation,
} from "@/features/auth/services";
import {
  activateAccountSchema,
  type ActivateAccountFormValues,
} from "@/features/auth/validation/activate-account";

type ActivationView = "validating" | "password" | "invalid" | "unavailable";

const useActivateAccount = (token?: string) => {
  const router = useRouter();
  const [view, setView] = useState<ActivationView>(
    token ? "validating" : "password",
  );

  const {
    register,
    handleSubmit,
    reset,
    setError,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm<ActivateAccountFormValues>({
    resolver: zodResolver(activateAccountSchema),
    defaultValues: {
      password: "",
      confirmPassword: "",
    },
  });

  useEffect(() => {
    if (!token) {
      return;
    }

    let cancelled = false;

    void (async () => {
      const response = await validateActivation({ token });
      if (cancelled) {
        return;
      }

      if (response.result === "ACTIVATION_VALID") {
        setView("password");
        router.replace(ACTIVATE_ACCOUNT_ROUTE);
        router.refresh();
        return;
      }

      if (
        response.result === "NETWORK_ERROR" ||
        response.result === "SERVER_ERROR"
      ) {
        setView("unavailable");
        return;
      }

      setView("invalid");
    })();

    return () => {
      cancelled = true;
    };
  }, [router, token]);

  const onSubmit = useCallback(
    async (values: ActivateAccountFormValues) => {
      clearErrors("root");

      const response = await completeActivation({
        password: values.password,
      });

      if (response.result === "MFA_ENROLLMENT_REQUIRED") {
        reset();
        continueToMfaEnrollment(response.mfaEnrollmentToken);
        return;
      }

      if (
        response.result === "INVALID_ACTIVATION" ||
        response.result === "ACTIVATION_PROOF_MISSING"
      ) {
        setView("invalid");
        return;
      }

      setError("root", {
        message: response.message || TRANSPORT_MESSAGES.serverError,
      });
    },
    [clearErrors, reset, setError],
  );

  return {
    register,
    handleSubmit,
    errors,
    isSubmitting,
    onSubmit,
    view,
  };
};

export default useActivateAccount;
