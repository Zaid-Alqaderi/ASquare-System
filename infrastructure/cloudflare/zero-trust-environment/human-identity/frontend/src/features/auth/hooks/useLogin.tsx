"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useForm } from "react-hook-form";
import { LOGIN_MESSAGES } from "@/features/auth/content/login.content";
import { TRANSPORT_MESSAGES } from "@/features/auth/content/transport.content";
import { continueToMfaChallenge } from "@/features/auth/helpers/mfa-challenge.helpers";
import { mapApiError } from "@/features/auth/helpers/map-api-error.helpers";
import { login } from "@/features/auth/services";
import {
  loginSchema,
  type LoginFormValues,
} from "@/features/auth/validation/login";
import { useCallback } from "react";

const useLogin = () => {
  const {
    register,
    handleSubmit,
    setError,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: {
      email: "",
      password: "",
    },
  });

  const onSubmit = useCallback(
    async (values: LoginFormValues) => {
      clearErrors("root");

      const response = await login(values);

      if (response.result === "MFA_REQUIRED") {
        try {
          await continueToMfaChallenge(response.mfaPendingProof);
        } catch (error) {
          const mapped = mapApiError(error);
          setError("root", { message: mapped.message });
        }
        return;
      }

      if (response.result === "ACCOUNT_LOCKED") {
        setError("root", {
          message: response.message || LOGIN_MESSAGES.accountLocked,
        });
        return;
      }

      if (response.result === "ACCOUNT_INACTIVE") {
        setError("root", {
          message: response.message || LOGIN_MESSAGES.accountInactive,
        });
        return;
      }

      if (response.result === "NETWORK_ERROR") {
        setError("root", {
          message: response.message || TRANSPORT_MESSAGES.networkError,
        });
        return;
      }

      if (response.result === "SERVER_ERROR") {
        setError("root", {
          message: response.message || TRANSPORT_MESSAGES.serverError,
        });
        return;
      }

      setError("root", {
        message: response.message || LOGIN_MESSAGES.genericError,
      });
    },
    [clearErrors, setError],
  );

  return {
    register,
    handleSubmit,
    setError,
    clearErrors,
    errors,
    isSubmitting,
    onSubmit,
  };
};

export default useLogin;
