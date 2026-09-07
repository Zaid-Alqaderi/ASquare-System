"use client";

import Link from "next/link";
import { PasswordRequirements } from "./PasswordRequirements";
import { LOGIN_ROUTE } from "@/features/auth/config";
import { ACTIVATE_ACCOUNT_MESSAGES } from "@/features/auth/content/activate-account.content";
import { TOKEN_MESSAGES } from "@/features/auth/content/token.content";
import useActivateAccount from "@/features/auth/hooks/useActivateAccount";
import {
  AuthCard,
  FormError,
  FormSuccess,
  PasswordField,
  SubmitButton,
} from "@/shared/components/ui";

export function ActivateAccount() {
  const {
    register,
    handleSubmit,
    errors,
    isSubmitting,
    onSubmit,
    tokenState,
    enrollmentProof,
    onContinueToMfaEnrollment,
  } = useActivateAccount();

  if (enrollmentProof) {
    return (
      <AuthCard title="Account activated">
        <FormSuccess
          title="Password created"
          message={ACTIVATE_ACCOUNT_MESSAGES.success}
        >
          <button
            type="button"
            className="inline-flex w-full min-h-11 cursor-pointer items-center justify-center rounded-lg border-0 bg-asquare-primary px-4 py-3 font-semibold text-on-primary no-underline transition-colors duration-200 hover:bg-asquare-primary-600 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40 disabled:cursor-not-allowed disabled:opacity-70"
            onClick={onContinueToMfaEnrollment}
          >
            Continue to MFA enrollment
          </button>
        </FormSuccess>
      </AuthCard>
    );
  }

  if (tokenState === "expired" || tokenState === "invalid") {
    return (
      <AuthCard
        title="Activate account"
        description="This activation link cannot be used."
        footer={
          <p>
            <Link
              className="w-fit font-semibold text-asquare-primary no-underline transition-colors duration-200 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
              href={LOGIN_ROUTE}
            >
              Back to sign in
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
      title="Activate account"
      description="Create your password to finish activating your A Square account."
      footer={<p>After activation you will continue to MFA enrollment.</p>}
    >
      <form className="grid gap-5" onSubmit={handleSubmit(onSubmit)} noValidate>
        <FormError message={errors.root?.message} />

        <PasswordField
          id="activate-password"
          label="Password"
          autoComplete="new-password"
          error={errors.password?.message}
          disabled={isSubmitting}
          required
          {...register("password")}
        />

        <PasswordRequirements />

        <PasswordField
          id="activate-confirm-password"
          label="Confirm password"
          autoComplete="new-password"
          error={errors.confirmPassword?.message}
          disabled={isSubmitting}
          required
          {...register("confirmPassword")}
        />

        <SubmitButton loading={isSubmitting} loadingLabel="Activating…">
          Activate account
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
