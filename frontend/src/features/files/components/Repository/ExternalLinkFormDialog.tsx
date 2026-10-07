"use client";

import { useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type { RepositoryExternalLink } from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";

const inputClass =
  "mt-1.5 w-full rounded-lg border border-asquare-input bg-asquare-panel p-2.5 text-xs text-primary outline-none transition-colors duration-200 focus:border-asquare-primary";

export function ExternalLinkFormDialog({
  editing,
  onClose,
  onSaved,
}: {
  /** null to create a new link, or an existing link to edit it. */
  editing: RepositoryExternalLink | null;
  onClose: () => void;
  onSaved: (link: RepositoryExternalLink, message: string) => void;
}) {
  const [displayName, setDisplayName] = useState(editing?.displayName ?? "");
  const [url, setUrl] = useState(editing?.url ?? "");
  const [description, setDescription] = useState(editing?.description ?? "");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      const saved = editing
        ? await api.files.links.update(editing.id, {
            rowVersion: editing.rowVersion,
            displayName,
            url,
            description,
          })
        : await api.files.links.create({ displayName, url, description });
      onSaved(saved, editing ? "Link updated." : "Link added.");
    } catch (caught) {
      setError(describeApiError(caught, "The link could not be saved."));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal title={editing ? "Edit link" : "Add link"} onClose={saving ? () => undefined : onClose}>
      <form onSubmit={submit} className="mt-4 space-y-4 text-xs">
        <label className="block font-medium text-primary">
          Name
          <input
            required
            autoFocus
            type="text"
            maxLength={255}
            placeholder="e.g. 2025 Campaign Assets (Drive)"
            value={displayName}
            onChange={(event) => setDisplayName(event.target.value)}
            className={inputClass}
          />
        </label>
        <label className="block font-medium text-primary">
          URL
          <input
            required
            type="url"
            maxLength={2048}
            placeholder="https://drive.google.com/..."
            value={url}
            onChange={(event) => setUrl(event.target.value)}
            className={inputClass}
          />
        </label>
        <label className="block font-medium text-primary">
          Description (optional)
          <textarea
            rows={3}
            maxLength={4000}
            value={description}
            onChange={(event) => setDescription(event.target.value)}
            className={inputClass}
          />
        </label>

        {error && <Notice tone="error">{error}</Notice>}

        <div className="flex justify-end gap-2 border-t border-asquare-border pt-4">
          <button
            type="button"
            onClick={onClose}
            disabled={saving}
            className="min-h-9 cursor-pointer rounded-lg border border-asquare-input px-4 font-semibold text-primary transition-colors duration-200 hover:bg-asquare-primary/10 disabled:opacity-50"
          >
            Cancel
          </button>
          <button
            type="submit"
            disabled={!displayName.trim() || !url.trim() || saving}
            className="min-h-9 cursor-pointer rounded-lg bg-asquare-primary px-4 font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600 disabled:cursor-not-allowed disabled:opacity-50"
          >
            {saving ? "Saving..." : editing ? "Save" : "Add link"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
