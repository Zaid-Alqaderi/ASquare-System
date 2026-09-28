"use client";

import { useState } from "react";
import { Badge } from "@/shared/components/ui";
import type {
  WebsiteApiClientRotation,
  WebsiteApiClientStatus,
} from "@/shared/lib/api";
import { WEBSITES_CONTENT } from "@/features/services/content";
import {
  Modal,
  Section,
  dangerButtonClass,
  primaryButtonClass,
  secondaryButtonClass,
} from "./ui";

const copy = WEBSITES_CONTENT.connection;

function formatWhen(value: string | null) {
  if (!value) return copy.never;
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
}

/**
 * The public site's machine client. Shows status only; a rotation issues a new credential whose secret is displayed in a
 * dialog exactly once. Older credentials keep working until they are revoked, so switching the public site over is not
 * a race.
 */
export function ConnectionSection({
  client,
  error,
  busy,
  secret,
  onRotate,
  onRevokePrevious,
  onDismissSecret,
}: {
  client: WebsiteApiClientStatus | null;
  error: string | null;
  busy: "rotate" | "revoke" | null;
  secret: WebsiteApiClientRotation | null;
  onRotate: () => void;
  onRevokePrevious: () => void;
  onDismissSecret: () => void;
}) {
  const [confirming, setConfirming] = useState(false);
  const active = client?.status === "Active";

  return (
    <Section
      title={copy.title}
      sub={copy.sub}
      action={
        <div className="flex flex-wrap gap-2">
          {client && client.activeCredentialCount > 1 ? (
            <button
              type="button"
              className={secondaryButtonClass}
              disabled={busy !== null}
              onClick={onRevokePrevious}
              data-testid="website-revoke-previous"
            >
              {busy === "revoke" ? copy.revoking : copy.revokePrevious}
            </button>
          ) : null}
          <button
            type="button"
            className={primaryButtonClass}
            disabled={busy !== null || !active}
            onClick={() => setConfirming(true)}
            data-testid="website-rotate"
          >
            {busy === "rotate" ? copy.rotating : copy.rotate}
          </button>
        </div>
      }
    >
      {error ? (
        <p
          role="alert"
          className="rounded-lg border border-asquare-destructive/40 p-3 text-xs text-asquare-destructive"
        >
          {error}
        </p>
      ) : null}

      {client ? (
        <dl
          className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4"
          data-testid="website-connection"
        >
          <div>
            <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
              {copy.clientId}
            </dt>
            <dd className="mt-1 break-all font-mono text-sm text-primary">
              {client.clientId}
            </dd>
          </div>
          <div>
            <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
              {copy.status}
            </dt>
            <dd className="mt-1">
              <Badge tone={active ? "green" : "red"} dot>
                {client.status}
              </Badge>
            </dd>
          </div>
          <div>
            <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
              {copy.credentials}
            </dt>
            <dd className="mt-1 text-sm text-primary">
              {client.activeCredentialCount}
            </dd>
          </div>
          <div>
            <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
              {copy.lastRotated}
            </dt>
            <dd className="mt-1 text-sm text-primary">
              {formatWhen(client.lastRotatedAt)}
            </dd>
          </div>
        </dl>
      ) : null}

      {client && client.activeCredentialCount > 1 ? (
        <p className="text-xs text-asquare-warning">{copy.revokeHint}</p>
      ) : null}

      {confirming ? (
        <Modal
          title={copy.rotateConfirmTitle}
          description={copy.rotateConfirmBody}
          onClose={() => setConfirming(false)}
        >
          <div className="flex justify-end gap-2">
            <button
              type="button"
              className={secondaryButtonClass}
              onClick={() => setConfirming(false)}
            >
              {copy.cancel}
            </button>
            <button
              type="button"
              className={primaryButtonClass}
              onClick={() => {
                setConfirming(false);
                onRotate();
              }}
              data-testid="website-rotate-confirm"
            >
              {copy.rotateConfirm}
            </button>
          </div>
        </Modal>
      ) : null}

      {secret ? (
        <SecretDialog secret={secret.secret} onDone={onDismissSecret} />
      ) : null}
    </Section>
  );
}

function SecretDialog({
  secret,
  onDone,
}: {
  secret: string;
  onDone: () => void;
}) {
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
      title={copy.secretTitle}
      description={copy.secretWarning}
      onClose={onDone}
      dismissible={false}
    >
      <div className="space-y-4" data-testid="website-secret-dialog">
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
          {copy.secretSteps.map((step) => (
            <li key={step}>{step}</li>
          ))}
        </ol>
        <div className="flex justify-end">
          <button type="button" className={dangerButtonClass} onClick={onDone}>
            {copy.secretDone}
          </button>
        </div>
      </div>
    </Modal>
  );
}
