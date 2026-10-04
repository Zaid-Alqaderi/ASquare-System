"use client";

import { PasswordRequirements } from "./PasswordRequirements";
import { ActivateAccountUnavailable } from "./ActivateAccountUnavailable";
import { ACTIVATE_ACCOUNT_MESSAGES } from "@/features/auth/content/activate-account.content";
import { TRANSPORT_MESSAGES } from "@/features/auth/content/transport.content";
import useActivateAccount from "@/features/auth/hooks/useActivateAccount";
import {
  AuthCard,
  FormError,
  PasswordField,
  SubmitButton,
} from "@/shared/components/ui";

export function ActivateAccount({ token }: { token?: string }) {
  const { register, handleSubmit, errors, isSubmitting, onSubmit, view } =
    useActivateAccount(token);

  if (view === "validating") {
    return (
      <AuthCard title="Activate your account" description="Step 1 of 2">
        <p className="m-0 text-[0.975rem] text-muted" role="status">
          {ACTIVATE_ACCOUNT_MESSAGES.validating}
        </p>
      </AuthCard>
    );
  }

  if (view === "unavailable") {
    return (
      <ActivateAccountUnavailable
        description="The activation service is unavailable."
        message={TRANSPORT_MESSAGES.networkError}
      />
    );
  }

  if (view === "invalid") {
    return <ActivateAccountUnavailable />;
  }

  return (
    <AuthCard
      title="Activate your account"
      description={`${ACTIVATE_ACCOUNT_MESSAGES.stepOf}. ${ACTIVATE_ACCOUNT_MESSAGES.createPassword}`}
    >
      <form className="grid gap-5" onSubmit={handleSubmit(onSubmit)} noValidate>
        <FormError message={errors.root?.message} />

        <PasswordField
          id="activate-password"
          label="New password"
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

        <SubmitButton
          loading={isSubmitting}
          loadingLabel={ACTIVATE_ACCOUNT_MESSAGES.continuing}
        >
          {ACTIVATE_ACCOUNT_MESSAGES.continue}
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
