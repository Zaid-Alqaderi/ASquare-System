"use client";

import { useState, type FormEvent, type ReactNode } from "react";
import type { EmploymentDetail, EmploymentMutationIds } from "@/shared/lib/api";
import { describeError, isConflict, shouldRotateIds } from "./errors";
import { useMutationIds } from "./useMutationIds";
import { reasonSchema, firstIssue } from "./validation";
import {
  dangerButtonClass,
  Field,
  inputClass,
  Modal,
  primaryButtonClass,
  secondaryButtonClass,
} from "./ui";

/**
 * One employment mutation: a reason (required by every backend mutation), any action-specific fields as `children`,
 * and a submit that runs `run` with this attempt's correlation/operation ids. A 409 (stale rowVersion, or a business
 * conflict) shows the backend's message and asks the parent to reload so the retry carries the fresh rowVersion.
 */
export function ActionDialog({
  title,
  description,
  submitLabel,
  destructive = false,
  children,
  validate,
  run,
  onSuccess,
  onConflict,
  onClose,
}: {
  title: string;
  description?: string;
  submitLabel: string;
  destructive?: boolean;
  children?: ReactNode;
  validate?: () => string | null;
  run: (
    reason: string,
    ids: EmploymentMutationIds,
  ) => Promise<EmploymentDetail>;
  onSuccess: (employee: EmploymentDetail) => void;
  onConflict: () => void;
  onClose: () => void;
}) {
  const ids = useMutationIds();
  const [reason, setReason] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState("");

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError("");

    const parsedReason = reasonSchema.safeParse(reason);
    const problem = validate?.() ?? firstIssue(parsedReason);
    if (problem || !parsedReason.success) {
      setError(problem ?? "Reason is required.");
      return;
    }

    setSubmitting(true);
    try {
      const updated = await run(parsedReason.data, ids.current());
      ids.rotate();
      onSuccess(updated);
    } catch (cause) {
      if (shouldRotateIds(cause)) {
        ids.rotate();
      }
      if (isConflict(cause)) {
        onConflict();
        setError(
          `${describeError(cause, "The request conflicted.")} The latest version was reloaded — review it and try again.`,
        );
      } else {
        setError(describeError(cause, "The request failed."));
      }
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <Modal title={title} description={description} onClose={onClose}>
      <form className="grid gap-4" onSubmit={onSubmit}>
        {children}
        <Field
          label="Reason *"
          hint="Recorded in the employee's audit history."
        >
          <textarea
            required
            className={inputClass}
            rows={3}
            value={reason}
            maxLength={1000}
            onChange={(event) => setReason(event.target.value)}
          />
        </Field>
        {error ? (
          <p className="text-sm text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={submitting}
          >
            Cancel
          </button>
          <button
            type="submit"
            className={destructive ? dangerButtonClass : primaryButtonClass}
            disabled={submitting}
          >
            {submitting ? "Working…" : submitLabel}
          </button>
        </div>
      </form>
    </Modal>
  );
}
