"use client";

import { useState } from "react";
import type { SecretCategory } from "@/shared/lib/api";
import { describeApiError } from "@/shared/lib/api";
import { SECRET_MANAGEMENT_CONTENT } from "../content";
import type { CreateCredentialFields } from "../useCredentialsPanel";
import {
  Field,
  Modal,
  inputClass,
  primaryButtonClass,
  secondaryButtonClass,
} from "./ui";

export function CreateCredentialDialog({
  category,
  submitting,
  onCancel,
  onSubmit,
}: {
  category: SecretCategory;
  submitting: boolean;
  onCancel: () => void;
  onSubmit: (fields: CreateCredentialFields) => Promise<void>;
}) {
  const copy = SECRET_MANAGEMENT_CONTENT;
  const tab = copy.tabs[category];
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [consumer, setConsumer] = useState("");
  const [notes, setNotes] = useState("");
  const [expiresAt, setExpiresAt] = useState("");
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    if (!name.trim()) {
      setError(copy.createDialog.nameRequired);
      return;
    }
    setError(null);
    try {
      await onSubmit({
        name: name.trim(),
        description: description.trim() || null,
        consumer: consumer.trim() || null,
        notes: notes.trim() || null,
        expiresAt: expiresAt ? new Date(`${expiresAt}T00:00:00Z`).toISOString() : null,
      });
    } catch (submitError) {
      setError(
        describeApiError(submitError, "The credential could not be created."),
      );
    }
  };

  return (
    <Modal title={copy.createDialog.title} onClose={onCancel}>
      <div className="space-y-4">
        {error ? (
          <p
            role="alert"
            className="rounded-lg border border-asquare-destructive/40 p-3 text-xs text-asquare-destructive"
          >
            {error}
          </p>
        ) : null}
        <Field label={copy.createDialog.name}>
          {(id) => (
            <input
              id={id}
              className={inputClass}
              value={name}
              maxLength={200}
              placeholder={copy.createDialog.namePlaceholder}
              onChange={(event) => setName(event.target.value)}
            />
          )}
        </Field>
        <Field label={tab.consumerLabel}>
          {(id) => (
            <input
              id={id}
              className={inputClass}
              value={consumer}
              maxLength={200}
              placeholder={tab.consumerPlaceholder}
              onChange={(event) => setConsumer(event.target.value)}
            />
          )}
        </Field>
        <Field label={copy.createDialog.description}>
          {(id) => (
            <textarea
              id={id}
              className={inputClass}
              rows={2}
              value={description}
              maxLength={1000}
              placeholder={copy.createDialog.descriptionPlaceholder}
              onChange={(event) => setDescription(event.target.value)}
            />
          )}
        </Field>
        <Field label={copy.createDialog.expiresAt}>
          {(id) => (
            <input
              id={id}
              type="date"
              className={inputClass}
              value={expiresAt}
              onChange={(event) => setExpiresAt(event.target.value)}
            />
          )}
        </Field>
        <Field label={copy.createDialog.notes}>
          {(id) => (
            <textarea
              id={id}
              className={inputClass}
              rows={2}
              value={notes}
              maxLength={4000}
              placeholder={copy.createDialog.notesPlaceholder}
              onChange={(event) => setNotes(event.target.value)}
            />
          )}
        </Field>
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onCancel}
            disabled={submitting}
          >
            {copy.createDialog.cancel}
          </button>
          <button
            type="button"
            className={primaryButtonClass}
            onClick={() => void submit()}
            disabled={submitting}
          >
            {submitting ? copy.createDialog.submitting : copy.createDialog.submit}
          </button>
        </div>
      </div>
    </Modal>
  );
}
