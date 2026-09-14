"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useForm } from "react-hook-form";
import { PasswordRequirements } from "./PasswordRequirements";
import { FORGOT_PASSWORD_ROUTE, LOGIN_ROUTE } from "@/features/auth/config";
import { TRANSPORT_MESSAGES } from "@/features/auth/content/transport.content";
import { resetPassword } from "@/features/auth/services";
import {
  resetPasswordSchema,
  type ResetPasswordFormValues,
} from "@/features/auth/validation/reset-password";
import {
  AuthCard,
  FormError,
  PasswordField,
  SubmitButton,
} from "@/shared/components/ui";

export function ResetPassword() {
  const router = useRouter();
  const {
    register,
    handleSubmit,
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

    const response = await resetPassword({
      newPassword: values.newPassword,
    });

    if (response.result === "SUCCESS") {
      router.replace(LOGIN_ROUTE);
      return;
    }

    if (
      response.result === "TOKEN_EXPIRED" ||
      response.result === "TOKEN_INVALID"
    ) {
      router.replace(`${FORGOT_PASSWORD_ROUTE}?reason=invalid`);
      return;
    }

    setError("root", {
      message: response.message || TRANSPORT_MESSAGES.serverError,
    });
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
