"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { LOGIN_ROUTE } from "@/features/auth/config";
import { FORGOT_PASSWORD_MESSAGES } from "@/features/auth/content/forgot-password.content";
import { TRANSPORT_MESSAGES } from "@/features/auth/content/transport.content";
import { forgotPassword } from "@/features/auth/services";
import {
  forgotPasswordSchema,
  type ForgotPasswordFormValues,
} from "@/features/auth/validation/forgot-password";
import {
  AuthCard,
  FormError,
  FormField,
  FormSuccess,
  SubmitButton,
} from "@/shared/components/ui";

export function ForgotPassword() {
  const searchParams = useSearchParams();
  const reason = searchParams.get("reason");
  const [isSuccess, setIsSuccess] = useState(false);
  const {
    register,
    handleSubmit,
    setError,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm<ForgotPasswordFormValues>({
    resolver: zodResolver(forgotPasswordSchema),
    defaultValues: {
      email: "",
    },
  });

  async function onSubmit(values: ForgotPasswordFormValues) {
    clearErrors("root");

    try {
      await forgotPassword(values);
      setIsSuccess(true);
    } catch {
      setError("root", { message: TRANSPORT_MESSAGES.networkError });
    }
  }

  return (
    <AuthCard
      title="Forgot password"
      description="Enter your work email. We will send reset instructions if an account exists."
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
      {isSuccess ? (
        <FormSuccess
          title="Check your email"
          message={FORGOT_PASSWORD_MESSAGES.success}
        >
          <Link
            className="w-fit font-semibold text-asquare-primary no-underline transition-colors duration-200 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
            href={LOGIN_ROUTE}
          >
            Return to login
          </Link>
        </FormSuccess>
      ) : (
        <form
          className="grid gap-5"
          onSubmit={handleSubmit(onSubmit)}
          noValidate
        >
          {reason === "invalid" ? (
            <FormError message={FORGOT_PASSWORD_MESSAGES.requestAgain} />
          ) : null}
          <FormError message={errors.root?.message} />

          <FormField
            id="forgot-email"
            label="Work email"
            type="email"
            autoComplete="username"
            inputMode="email"
            error={errors.email?.message}
            disabled={isSubmitting}
            required
            placeholder="username@a-square.org"
            {...register("email")}
          />

          <SubmitButton loading={isSubmitting} loadingLabel="Sending…">
            Send reset instructions
          </SubmitButton>
        </form>
      )}
    </AuthCard>
  );
}
