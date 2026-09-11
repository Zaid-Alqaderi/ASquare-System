"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useMemo, useState } from "react";
import { useForm } from "react-hook-form";
import { PasswordRequirements } from "./PasswordRequirements";
import { FORGOT_PASSWORD_ROUTE, LOGIN_ROUTE } from "@/features/auth/config";
import { RESET_PASSWORD_MESSAGES } from "@/features/auth/content/reset-password.content";
import { TOKEN_MESSAGES } from "@/features/auth/content/token.content";
import { TRANSPORT_MESSAGES } from "@/features/auth/content/transport.content";
import { resetPassword } from "@/features/auth/services";
import {
  resetPasswordSchema,
  type ResetPasswordFormValues,
} from "@/features/auth/validation/reset-password";
import {
  AuthCard,
  FormError,
  FormSuccess,
  PasswordField,
  SubmitButton,
} from "@/shared/components/ui";

export function ResetPassword() {
  const searchParams = useSearchParams();
  const token = useMemo(
    () => searchParams.get("token")?.trim() ?? "",
    [searchParams],
  );

  const [tokenState, setTokenState] = useState<"ready" | "expired" | "invalid">(
    token ? "ready" : "invalid",
  );
  const [isSuccess, setIsSuccess] = useState(false);

  const {
    register,
    handleSubmit,
    reset,
    setError,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm<ResetPasswordFormValues>({
    resolver: zodResolver(resetPasswordSchema),
    defaultValues: {
      newPassword: "",
      confirmPassword: "",
    },
  });

  async function onSubmit(values: ResetPasswordFormValues) {
    clearErrors("root");

    if (!token) {
      setTokenState("invalid");
      setError("root", { message: RESET_PASSWORD_MESSAGES.missingToken });
      return;
    }

    const response = await resetPassword({
      token,
      newPassword: values.newPassword,
    });

    if (response.result === "SUCCESS") {
      reset();
      setIsSuccess(true);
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
  }

  if (isSuccess) {
    return (
      <AuthCard title="Password updated">
        <FormSuccess title="Success" message={RESET_PASSWORD_MESSAGES.success}>
          <Link
            className="inline-flex w-full min-h-11 cursor-pointer items-center justify-center rounded-lg border-0 bg-asquare-primary px-4 py-3 font-semibold text-on-primary no-underline transition-colors duration-200 hover:bg-asquare-primary-600 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40 disabled:cursor-not-allowed disabled:opacity-70"
            href={LOGIN_ROUTE}
          >
            Continue to login
          </Link>
        </FormSuccess>
      </AuthCard>
    );
  }

  if (tokenState === "expired" || tokenState === "invalid") {
    return (
      <AuthCard
        title="Reset password"
        description="This reset link cannot be used."
        footer={
          <p>
            <Link
              className="w-fit font-semibold text-asquare-primary no-underline transition-colors duration-200 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
              href={FORGOT_PASSWORD_ROUTE}
            >
              Request a new reset link
            </Link>
          </p>
        }
      >
        <FormError
          message={
            tokenState === "expired"
              ? TOKEN_MESSAGES.expired
              : TOKEN_MESSAGES.invalid
          }
        />
      </AuthCard>
    );
  }

  return (
    <AuthCard
      title="Reset password"
      description="Choose a new password for your A Square account."
      footer={
        <p>
          <Link
            className="w-fit font-semibold text-asquare-primary no-underline transition-colors duration-200 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
            href={LOGIN_ROUTE}
          >
            Back to login
          </Link>
        </p>
      }
    >
      <form className="grid gap-5" onSubmit={handleSubmit(onSubmit)} noValidate>
        <FormError message={errors.root?.message} />

        <PasswordField
          id="reset-new-password"
          label="New password"
          autoComplete="new-password"
          error={errors.newPassword?.message}
          disabled={isSubmitting}
          required
          {...register("newPassword")}
        />

        <PasswordRequirements />

        <PasswordField
          id="reset-confirm-password"
          label="Confirm password"
          autoComplete="new-password"
          error={errors.confirmPassword?.message}
          disabled={isSubmitting}
          required
          {...register("confirmPassword")}
        />

        <SubmitButton loading={isSubmitting} loadingLabel="Updating password…">
          Update password
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
