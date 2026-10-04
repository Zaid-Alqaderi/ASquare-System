"use client";

import { useState } from "react";
import type { SecretCategory, SecretCredentialSummary } from "@/shared/lib/api";
import { SECRET_MANAGEMENT_CONTENT } from "../content";
import { useCredentialsPanel } from "../useCredentialsPanel";
import { AuditHistoryDialog } from "./AuditHistoryDialog";
import { CreateCredentialDialog } from "./CreateCredentialDialog";
import { CredentialDetailDialog } from "./CredentialDetailDialog";
import { CredentialTable } from "./CredentialTable";
import { RevealSecretDialog } from "./RevealSecretDialog";
import { Modal, inputClass, primaryButtonClass, secondaryButtonClass } from "./ui";

type Confirm =
  | { kind: "rotate"; credential: SecretCredentialSummary }
  | { kind: "revoke"; credential: SecretCredentialSummary };

/** Everything one Secret Management tab needs: search, table, create/rotate/revoke flows, reveal and audit dialogs. */
export function CredentialsTabPanel({ category }: { category: SecretCategory }) {
  const copy = SECRET_MANAGEMENT_CONTENT;
  const tab = copy.tabs[category];
  const panel = useCredentialsPanel(category);
  const canRevoke = category !== "InternalWorker";

  const [creatingOpen, setCreatingOpen] = useState(false);
  const [confirm, setConfirm] = useState<Confirm | null>(null);
  const [viewing, setViewing] = useState<SecretCredentialSummary | null>(null);
  const [auditing, setAuditing] = useState<SecretCredentialSummary | null>(null);

  return (
    <div className="space-y-4">
      <p className="text-sm text-muted">{tab.description}</p>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <input
          className={`${inputClass} max-w-sm`}
          value={panel.search}
          onChange={(event) => panel.setSearch(event.target.value)}
          placeholder={copy.search}
          aria-label={copy.search}
        />
        <button
          type="button"
          className={primaryButtonClass}
          onClick={() => setCreatingOpen(true)}
        >
          {copy.create}
        </button>
      </div>

      {panel.actionError ? (
        <p
          role="alert"
          className="rounded-lg border border-asquare-destructive/40 p-3 text-xs text-asquare-destructive"
        >
          {panel.actionError}
        </p>
      ) : null}

      {panel.load.status === "loading" ? (
        <p className="text-sm text-muted">…</p>
      ) : null}

      {panel.load.status === "error" ? (
        <div className="rounded-xl border border-asquare-destructive/40 p-6 text-center">
          <p className="text-sm text-asquare-destructive">
            {panel.load.message}
          </p>
          <button
            type="button"
            className={`${secondaryButtonClass} mt-3`}
            onClick={panel.reload}
          >
            {copy.retry}
          </button>
        </div>
      ) : null}

      {panel.load.status === "ready" ? (
        <CredentialTable
          credentials={panel.credentials}
          busyId={panel.busyId}
          onView={setViewing}
          onAudit={setAuditing}
          onRotate={(credential) => setConfirm({ kind: "rotate", credential })}
          onRevoke={
            canRevoke
              ? (credential) => setConfirm({ kind: "revoke", credential })
              : undefined
          }
        />
      ) : null}

      {creatingOpen ? (
        <CreateCredentialDialog
          category={category}
          submitting={panel.creating}
          onCancel={() => setCreatingOpen(false)}
          onSubmit={async (fields) => {
            await panel.create(fields);
            setCreatingOpen(false);
          }}
        />
      ) : null}

      {confirm?.kind === "rotate" ? (
        <Modal
          title={copy.rotateDialog.title}
          description={copy.rotateDialog.body}
          onClose={() => setConfirm(null)}
        >
          <div className="flex justify-end gap-2">
            <button
              type="button"
              className={secondaryButtonClass}
              onClick={() => setConfirm(null)}
            >
              {copy.rotateDialog.cancel}
            </button>
            <button
              type="button"
              className={primaryButtonClass}
              onClick={() => {
                const { credential } = confirm;
                setConfirm(null);
                void panel.rotate(credential.id);
              }}
            >
              {copy.rotateDialog.confirm}
            </button>
          </div>
        </Modal>
      ) : null}

      {confirm?.kind === "revoke" ? (
        <Modal
          title={copy.revokeDialog.title}
          description={copy.revokeDialog.body}
          onClose={() => setConfirm(null)}
        >
          <div className="flex justify-end gap-2">
            <button
              type="button"
              className={secondaryButtonClass}
              onClick={() => setConfirm(null)}
            >
              {copy.revokeDialog.cancel}
            </button>
            <button
              type="button"
              className="inline-flex items-center justify-center gap-2 rounded-lg bg-asquare-destructive px-4 py-2 text-xs font-semibold text-on-primary transition hover:opacity-90"
              onClick={() => {
                const { credential } = confirm;
                setConfirm(null);
                void panel.revoke(credential.id);
              }}
            >
              {copy.revokeDialog.confirm}
            </button>
          </div>
        </Modal>
      ) : null}

      {panel.reveal ? (
        <RevealSecretDialog
          secret={panel.reveal.secret}
          onDone={panel.dismissReveal}
        />
      ) : null}

      {viewing ? (
        <CredentialDetailDialog
          credentialId={viewing.id}
          onClose={() => setViewing(null)}
        />
      ) : null}

      {auditing ? (
        <AuditHistoryDialog
          credentialId={auditing.id}
          onClose={() => setAuditing(null)}
        />
      ) : null}
    </div>
  );
}
