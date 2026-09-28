"use client";

import { useState } from "react";
import { employmentApi, type ActivationEmailOutcome } from "@/shared/lib/api";
import { describeError } from "./errors";
import { primaryButtonClass, secondaryButtonClass } from "./ui";

/**
 * Resend button for `POST /employment/employees/{id}/activation`. The backend enforces the 5-minute spacing (409) and
 * only sends to PendingOnboarding employees, so no client-side timer is kept and its message is shown as is.
 */
export function ResendActivationButton({
  employeeId,
  displayName,
  primary = false,
  onSent,
}: {
  employeeId: string;
  displayName: string;
  primary?: boolean;
  onSent?: (outcome: ActivationEmailOutcome) => void;
}) {
  const [sending, setSending] = useState(false);
  const [message, setMessage] = useState("");
  const [failed, setFailed] = useState(false);

  async function resend() {
    setMessage("");
    setFailed(false);
    setSending(true);
    try {
      const outcome = await employmentApi.resendActivation(employeeId);
      setMessage(`Activation email sent to ${displayName}.`);
      onSent?.(outcome);
    } catch (cause) {
      setFailed(true);
      setMessage(
        describeError(cause, "Could not resend the activation email."),
      );
    } finally {
      setSending(false);
    }
  }

  return (
    <div className="space-y-2">
      <button
        type="button"
        className={primary ? primaryButtonClass : secondaryButtonClass}
        onClick={() => void resend()}
        disabled={sending}
      >
        {sending ? "Sending…" : "Resend activation email"}
      </button>
      {message ? (
        <p
          className={
            failed
              ? "text-sm text-asquare-destructive"
              : "text-sm text-asquare-success"
          }
          role={failed ? "alert" : "status"}
        >
          {message}
        </p>
      ) : null}
    </div>
  );
}

/** Outcome of the hire's activation email (`X-Activation-Email`). `NotSent` offers the resend route. */
export function ActivationEmailNotice({
  employeeId,
  displayName,
  outcome,
}: {
  employeeId: string;
  displayName: string;
  outcome: ActivationEmailOutcome | null;
}) {
  const [current, setCurrent] = useState(outcome);

  if (current === "Sent") {
    return (
      <p className="text-sm text-asquare-success" role="status">
        Activation email sent to {displayName}.
      </p>
    );
  }

  return (
    <div className="space-y-2">
      <p className="text-sm text-asquare-warning" role="status">
        {current === "NotSent"
          ? `The employee was created, but the activation email to ${displayName} was not sent.`
          : `The activation email status for ${displayName} is unknown.`}
      </p>
      <ResendActivationButton
        employeeId={employeeId}
        displayName={displayName}
        primary
        onSent={setCurrent}
      />
    </div>
  );
}
