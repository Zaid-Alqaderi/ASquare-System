"use client";

import { FormEvent } from "react";
import { CHALLENGE_MESSAGES } from "@/features/mfa/content/challenge.content";
import useChallenge from "@/features/mfa/hooks/useChallenge";
import {
  AuthCard,
  FormError,
  FormField,
  FormSuccess,
  SubmitButton,
} from "@/shared/components/ui";
import { SignInLink } from "../SignInLink";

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
          onSubmit={(event: FormEvent<HTMLFormElement>) => {
            event.preventDefault();
            // #region agent log
            fetch("http://127.0.0.1:7612/ingest/be9d3db2-169d-41f0-b156-aad4f388799a", {
              method: "POST",
              headers: {
                "Content-Type": "application/json",
                "X-Debug-Session-Id": "1cedc7",
              },
              body: JSON.stringify({
                sessionId: "1cedc7",
                runId: "query-code",
                hypothesisId: "A",
                location: "Challenge.tsx:recovery-form",
                message: "recovery submit preventDefault",
                data: {
                  search: window.location.search,
                  defaultPrevented: event.defaultPrevented,
                },
                timestamp: Date.now(),
              }),
            }).catch(() => {});
            // #endregion
            void handleSubmit(onSubmitRecovery)(event);
          }}
          noValidate
        >
          <FormError message={errors.root?.message} />
          {errors.root?.message === CHALLENGE_MESSAGES.expiredSession ||
          errors.root?.message === CHALLENGE_MESSAGES.pendingMissing ||
          errors.root?.message === CHALLENGE_MESSAGES.invalidProof ? (
            <p>
              <SignInLink />
            </p>
          ) : null}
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
            disabled={isSubmitting}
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

  const rootMessage = errors.root?.message;
  const showSignIn =
    rootMessage === CHALLENGE_MESSAGES.expiredSession ||
    rootMessage === CHALLENGE_MESSAGES.pendingMissing ||
    rootMessage === CHALLENGE_MESSAGES.invalidProof;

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
        onSubmit={(event: FormEvent<HTMLFormElement>) => {
          event.preventDefault();
          // #region agent log
          fetch("http://127.0.0.1:7612/ingest/be9d3db2-169d-41f0-b156-aad4f388799a", {
            method: "POST",
            headers: {
              "Content-Type": "application/json",
              "X-Debug-Session-Id": "1cedc7",
            },
            body: JSON.stringify({
              sessionId: "1cedc7",
              runId: "query-code",
              hypothesisId: "A",
              location: "Challenge.tsx:totp-form",
              message: "totp submit preventDefault",
              data: {
                search: window.location.search,
                defaultPrevented: event.defaultPrevented,
              },
              timestamp: Date.now(),
            }),
          }).catch(() => {});
          // #endregion
          void handleSubmit(onSubmitTotp)(event);
        }}
        noValidate
      >
        <FormError message={rootMessage} />
        {showSignIn ? (
          <p>
            <SignInLink />
          </p>
        ) : null}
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
          disabled={isSubmitting}
          loadingLabel={CHALLENGE_MESSAGES.verifying}
        >
          {CHALLENGE_MESSAGES.submitTotp}
        </SubmitButton>
      </form>
    </AuthCard>
  );
}
