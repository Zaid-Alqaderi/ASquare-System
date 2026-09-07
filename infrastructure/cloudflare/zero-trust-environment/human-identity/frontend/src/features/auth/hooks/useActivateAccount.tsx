"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useSearchParams } from "next/navigation";
import { useCallback, useMemo, useState } from "react";
import { useForm } from "react-hook-form";
import { ACTIVATE_ACCOUNT_MESSAGES } from "@/features/auth/content/activate-account.content";
import { TOKEN_MESSAGES } from "@/features/auth/content/token.content";
import { TRANSPORT_MESSAGES } from "@/features/auth/content/transport.content";
import { continueToMfaEnrollment } from "@/features/auth/helpers/mfa-enrollment.helpers";
import { activateAccount } from "@/features/auth/services";
import {
  activateAccountSchema,
  type ActivateAccountFormValues,
} from "@/features/auth/validation/activate-account";

const useActivateAccount = () => {
  const searchParams = useSearchParams();
  const token = useMemo(
    () => searchParams.get("token")?.trim() ?? "",
    [searchParams],
  );

  const [tokenState, setTokenState] = useState<"ready" | "expired" | "invalid">(
    token ? "ready" : "invalid",
  );
  const [enrollmentProof, setEnrollmentProof] = useState<string | undefined>();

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

  const onSubmit = useCallback(
    async (values: ActivateAccountFormValues) => {
      clearErrors("root");

      if (!token) {
        setTokenState("invalid");
        setError("root", { message: ACTIVATE_ACCOUNT_MESSAGES.missingToken });
        return;
      }

      const response = await activateAccount({
        token,
        password: values.password,
      });

      if (response.result === "SUCCESS") {
        reset();
        setEnrollmentProof(response.enrollmentProof);
        return;
      }

      if (response.result === "TOKEN_EXPIRED") {
        setTokenState("expired");
        setError("root", {
          message: response.message || TOKEN_MESSAGES.expired,
        });
        return;
      }

      if (response.result === "TOKEN_INVALID") {
        setTokenState("invalid");
        setError("root", {
          message: response.message || TOKEN_MESSAGES.invalid,
        });
        return;
      }

      setError("root", {
        message: response.message || TRANSPORT_MESSAGES.serverError,
      });
    },
    [clearErrors, reset, setError, token],
  );

  const onContinueToMfaEnrollment = useCallback(() => {
    if (!enrollmentProof) {
      return;
    }

    continueToMfaEnrollment(enrollmentProof);
  }, [enrollmentProof]);

  return {
    register,
    handleSubmit,
    errors,
    isSubmitting,
    onSubmit,
    tokenState,
    enrollmentProof,
    onContinueToMfaEnrollment,
  };
};

export default useActivateAccount;
