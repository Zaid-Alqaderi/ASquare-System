"use client";

import { CHALLENGE_MESSAGES } from "@/features/mfa/content/challenge.content";
import useChallenge from "@/features/mfa/hooks/useChallenge";
import {
  AuthCard,
  FormError,
  FormField,
  FormSuccess,
  SubmitButton,
} from "@/shared/components/ui";

export function Challenge() {
  const {
    mode,
    signedIn,
    switchMode,
    totpForm,
    recoveryForm,
    onSubmitTotp,
    onSubmitRecovery,
  } = useChallenge();

  if (signedIn) {
    return (
      <AuthCard title={CHALLENGE_MESSAGES.title}>
        <FormSuccess
          title={CHALLENGE_MESSAGES.successTitle}
          message={CHALLENGE_MESSAGES.successMessage}
        />
      </AuthCard>
    );
  }

  if (mode === "recovery") {
    const {
      register,
      handleSubmit,
      formState: { errors, isSubmitting },
    } = recoveryForm;

    return (
      <AuthCard
        title={CHALLENGE_MESSAGES.title}
        description={CHALLENGE_MESSAGES.recoveryDescription}
        footer={
          <p>
            <button
              type="button"
              className="cursor-pointer rounded-md border-0 bg-transparent p-0 font-semibold text-asquare-primary hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
              onClick={() => switchMode("totp")}
            >
              {CHALLENGE_MESSAGES.useTotp}
            </button>
          </p>
        }
      >
        <form
          className="grid gap-5"
          onSubmit={handleSubmit(onSubmitRecovery)}
          noValidate
        >
          <FormError message={errors.root?.message} />
          <FormField
            id="recovery-code"
            label={CHALLENGE_MESSAGES.recoveryLabel}
            autoComplete="off"
            spellCheck={false}
            error={errors.code?.message}
            hint={CHALLENGE_MESSAGES.recoveryHint}
            disabled={isSubmitting}
            required
            className="font-heading tracking-wide uppercase"
            {...register("code")}
          />
          <SubmitButton
            loading={isSubmitting}
            loadingLabel={CHALLENGE_MESSAGES.verifying}
          >
            {CHALLENGE_MESSAGES.submitRecovery}
          </SubmitButton>
        </form>
      </AuthCard>
    );
  }

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = totpForm;

  return (
    <AuthCard
      title={CHALLENGE_MESSAGES.title}
      description={CHALLENGE_MESSAGES.totpDescription}
      footer={
        <p>
          <button
            type="button"
            className="cursor-pointer rounded-md border-0 bg-transparent p-0 font-semibold text-asquare-primary hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
            onClick={() => switchMode("recovery")}
          >
            {CHALLENGE_MESSAGES.useRecovery}
          </button>
        </p>
      }
    >
      <form
        className="grid gap-5"
        onSubmit={handleSubmit(onSubmitTotp)}
        noValidate
      >
        <FormError message={errors.root?.message} />
        <FormField
          id="totp-code"
          label={CHALLENGE_MESSAGES.totpLabel}
          hint={CHALLENGE_MESSAGES.totpHint}
          error={errors.code?.message}
          disabled={isSubmitting}
          required
          autoFocus
          inputMode="numeric"
          autoComplete="one-time-code"
          maxLength={6}
          pattern="[0-9]*"
          spellCheck={false}
          className="font-heading tracking-widest"
          {...register("code", {
            onChange: (event) => {
              event.target.value = event.target.value
                .replace(/\D/g, "")
                .slice(0, 6);
              totpForm.clearErrors("root");
            },
          })}
        />
        <SubmitButton
          loading={isSubmitting}
          loadingLabel={CHALLENGE_MESSAGES.verifying}
        >
          {CHALLENGE_MESSAGES.submitTotp}
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
