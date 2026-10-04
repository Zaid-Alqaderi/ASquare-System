"use client";

import { ENROLL_MESSAGES } from "@/features/mfa/content/enroll.content";
import useEnroll from "@/features/mfa/hooks/useEnroll";
import {
  AuthCard,
  FormError,
  FormField,
  FormSuccess,
  QrCodeImage,
  RecoveryCodesPanel,
  SecretField,
  SubmitButton,
} from "@/shared/components/ui";
import { MissingProofCard } from "../MissingProofCard";
import { SignInLink } from "../SignInLink";

export function Enroll({ token }: { token?: string }) {
  const {
    view,
    step,
    setupError,
    sharedSecret,
    otpauthUrl,
    recoveryCodes,
    confirmForm,
    savedForm,
    continueToConfirm,
    onConfirm,
    onFinish,
  } = useEnroll(token);

  if (view === "validating") {
    return (
      <AuthCard title={ENROLL_MESSAGES.setupTitle}>
        <p className="m-0 text-sm text-muted" role="status">
          {ENROLL_MESSAGES.validating}
        </p>
      </AuthCard>
    );
  }

  if (view === "invalid") {
    return <MissingProofCard title={ENROLL_MESSAGES.setupTitle} />;
  }

  if (step === "loading") {
    return (
      <AuthCard title={ENROLL_MESSAGES.setupTitle}>
        <p className="m-0 text-sm text-muted">{ENROLL_MESSAGES.loading}</p>
      </AuthCard>
    );
  }

  if (setupError) {
    return (
      <AuthCard
        title={ENROLL_MESSAGES.setupTitle}
        footer={
          <p>
            <SignInLink />
          </p>
        }
      >
        <FormError message={setupError} />
      </AuthCard>
    );
  }

  if (step === "complete") {
    return (
      <AuthCard title={ENROLL_MESSAGES.setupTitle}>
        <FormSuccess
          title={ENROLL_MESSAGES.successTitle}
          message={ENROLL_MESSAGES.successMessage}
        >
          <p>
            <SignInLink />
          </p>
        </FormSuccess>
      </AuthCard>
    );
  }

  if (step === "recovery") {
    const {
      handleSubmit,
      setValue,
      watch,
      formState: { errors, isSubmitting },
    } = savedForm;
    const downloaded = watch("saved");

    return (
      <AuthCard
        title={ENROLL_MESSAGES.recoveryTitle}
        description={ENROLL_MESSAGES.recoveryDescription}
      >
        <form
          className="grid gap-5"
          onSubmit={handleSubmit(onFinish)}
          noValidate
        >
          <RecoveryCodesPanel
            codes={recoveryCodes}
            title={ENROLL_MESSAGES.recoveryCodesLabel}
            downloadLabel={ENROLL_MESSAGES.downloadLabel}
            downloadedLabel={ENROLL_MESSAGES.downloadedLabel}
            onDownloaded={() =>
              setValue("saved", true, { shouldDirty: true, shouldValidate: true })
            }
          />
          {!downloaded && (
            <p
              id="recovery-download-hint"
              className="m-0 text-sm text-muted"
              role="status"
            >
              {ENROLL_MESSAGES.downloadRequired}
            </p>
          )}
          {errors.saved?.message && (
            <p className="m-0 text-sm text-asquare-destructive" role="alert">
              {errors.saved.message}
            </p>
          )}
          <SubmitButton
            loading={isSubmitting}
            disabled={!downloaded}
            aria-describedby={downloaded ? undefined : "recovery-download-hint"}
            title={downloaded ? undefined : ENROLL_MESSAGES.downloadRequired}
          >
            {ENROLL_MESSAGES.finish}
          </SubmitButton>
        </form>
      </AuthCard>
    );
  }

  if (step === "confirm") {
    const {
      register,
      handleSubmit,
      formState: { errors, isSubmitting },
    } = confirmForm;

    return (
      <AuthCard
        title={ENROLL_MESSAGES.confirmTitle}
        description={ENROLL_MESSAGES.confirmDescription}
      >
        <form
          className="grid gap-5"
          onSubmit={handleSubmit(onConfirm)}
          noValidate
        >
          <FormError message={errors.root?.message} />
          <FormField
            id="enroll-totp"
            label={ENROLL_MESSAGES.totpLabel}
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
                confirmForm.clearErrors("root");
              },
            })}
          />
          <SubmitButton
            loading={isSubmitting}
            loadingLabel={ENROLL_MESSAGES.confirming}
          >
            {ENROLL_MESSAGES.confirmSubmit}
          </SubmitButton>
        </form>
      </AuthCard>
    );
  }

  return (
    <AuthCard
      title={ENROLL_MESSAGES.setupTitle}
      description={ENROLL_MESSAGES.setupDescription}
    >
      <div className="grid gap-5">
        <div className="flex justify-center">
          <QrCodeImage value={otpauthUrl} alt={ENROLL_MESSAGES.qrAlt} />
        </div>
        <SecretField
          label={ENROLL_MESSAGES.secretLabel}
          secret={sharedSecret}
          hint={ENROLL_MESSAGES.secretHint}
        />
        <button
          type="button"
          className="inline-flex w-full min-h-11 cursor-pointer items-center justify-center rounded-lg border-0 bg-asquare-primary px-4 py-3 font-semibold text-on-primary no-underline transition-colors duration-200 hover:bg-asquare-primary-600 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
          onClick={continueToConfirm}
        >
          {ENROLL_MESSAGES.continueToConfirm}
        </button>
      </div>
    </AuthCard>
  );
}
