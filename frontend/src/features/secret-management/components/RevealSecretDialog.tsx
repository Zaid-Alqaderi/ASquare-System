"use client";

import { useState } from "react";
import { SECRET_MANAGEMENT_CONTENT } from "../content";
import { Modal, dangerButtonClass, secondaryButtonClass } from "./ui";

/**
 * The one-time reveal: shown immediately after Create or Rotate, the only moments a secret is ever visible.
 * Held only in local component state, never persisted (no localStorage, no query string).
 */
export function RevealSecretDialog({
  secret,
  onDone,
}: {
  secret: string;
  onDone: () => void;
}) {
  const copy = SECRET_MANAGEMENT_CONTENT.secretDialog;
  const [copied, setCopied] = useState(false);

  const copySecret = async () => {
    try {
      await navigator.clipboard.writeText(secret);
      setCopied(true);
    } catch {
      /* the field is selectable; the person can copy it by hand */
    }
  };

  return (
    <Modal
      title={copy.title}
      description={copy.warning}
      onClose={onDone}
      dismissible={false}
    >
      <div className="space-y-4" data-testid="secret-reveal-dialog">
        <div className="flex gap-2">
          <input
            readOnly
            value={secret}
            aria-label="New secret"
            onFocus={(event) => event.currentTarget.select()}
            className="min-w-0 flex-1 rounded-lg border border-asquare-border bg-asquare-muted px-3 py-2 font-mono text-xs text-primary"
          />
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={() => void copySecret()}
          >
            {copied ? copy.copied : copy.copy}
          </button>
        </div>
        <ol className="list-decimal space-y-1 pl-5 text-xs leading-relaxed text-muted">
          {copy.steps.map((step) => (
            <li key={step}>{step}</li>
          ))}
        </ol>
        <div className="flex justify-end">
          <button type="button" className={dangerButtonClass} onClick={onDone}>
            {copy.done}
          </button>
        </div>
      </div>
    </Modal>
  );
}
