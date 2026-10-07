"use client";

import { useState, type FormEvent } from "react";
import {
  committeesApi,
  newEmploymentMutationIds,
  type CommitteeDetail,
  type PermissionDefinition,
} from "@/shared/lib/api";
import { describeError } from "../errors";
import {
  Field,
  inputClass,
  Modal,
  primaryButtonClass,
  secondaryButtonClass,
} from "../ui";
import { PermissionPicker } from "./PermissionPicker";

export function CreateCommitteeDialog({
  catalog,
  onClose,
  onCreated,
}: {
  catalog: PermissionDefinition[];
  onClose: () => void;
  onCreated: (committee: CommitteeDetail) => void;
}) {
  const [displayName, setDisplayName] = useState("");
  const [description, setDescription] = useState("");
  const [permissionCodes, setPermissionCodes] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!displayName.trim()) {
      setError("Name is required.");
      return;
    }

    setBusy(true);
    setError("");
    try {
      const committee = await committeesApi.create(
        {
          displayName: displayName.trim(),
          description: description.trim() || null,
          permissionCodes,
        },
        newEmploymentMutationIds(),
      );
      onCreated(committee);
    } catch (cause) {
      setError(describeError(cause, "Could not create the committee."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      title="New committee"
      description="Members will inherit every permission selected here."
      onClose={onClose}
    >
      <form className="grid gap-4" onSubmit={submit}>
        <Field label="Name *">
          <input
            required
            className={inputClass}
            value={displayName}
            maxLength={200}
            onChange={(e) => setDisplayName(e.target.value)}
          />
        </Field>
        <Field label="Description">
          <textarea
            className={inputClass}
            value={description}
            maxLength={2000}
            rows={3}
            onChange={(e) => setDescription(e.target.value)}
          />
        </Field>
        <PermissionPicker
          catalog={catalog}
          selected={permissionCodes}
          disabled={busy}
          onChange={setPermissionCodes}
        />
        {error ? (
          <p className="text-xs text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={busy}
          >
            Cancel
          </button>
          <button type="submit" className={primaryButtonClass} disabled={busy}>
            {busy ? "Creating…" : "Create committee"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
