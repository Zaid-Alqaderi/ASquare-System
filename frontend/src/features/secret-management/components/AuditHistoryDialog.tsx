"use client";

import { useEffect, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type { SecretAuditEntry } from "@/shared/lib/api";
import { SECRET_MANAGEMENT_CONTENT } from "../content";
import { Modal, secondaryButtonClass } from "./ui";

type Load =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; entries: SecretAuditEntry[] };

function formatWhen(value: string) {
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
}

export function AuditHistoryDialog({
  credentialId,
  onClose,
}: {
  credentialId: string;
  onClose: () => void;
}) {
  const copy = SECRET_MANAGEMENT_CONTENT.auditDialog;
  const [load, setLoad] = useState<Load>({ status: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    setLoad({ status: "loading" });
    api.secrets
      .auditHistory(credentialId, controller.signal)
      .then((entries) => setLoad({ status: "ready", entries }))
      .catch((error: unknown) => {
        if (error instanceof DOMException && error.name === "AbortError")
          return;
        setLoad({
          status: "error",
          message: describeApiError(error, copy.loadFailed),
        });
      });
    return () => controller.abort();
  }, [credentialId, copy.loadFailed]);

  return (
    <Modal title={copy.title} onClose={onClose}>
      <div className="space-y-4">
        {load.status === "loading" ? (
          <p className="text-sm text-muted">…</p>
        ) : null}
        {load.status === "error" ? (
          <p role="alert" className="text-xs text-asquare-destructive">
            {load.message}
          </p>
        ) : null}
        {load.status === "ready" && load.entries.length === 0 ? (
          <p className="text-sm text-muted">{copy.empty}</p>
        ) : null}
        {load.status === "ready" && load.entries.length > 0 ? (
          <div className="max-h-80 overflow-y-auto rounded-lg border border-asquare-border">
            <table className="w-full text-left text-xs">
              <thead className="bg-asquare-muted font-semibold uppercase tracking-wider text-muted">
                <tr>
                  <th className="px-3 py-2">{copy.columns.action}</th>
                  <th className="px-3 py-2">{copy.columns.actor}</th>
                  <th className="px-3 py-2">{copy.columns.occurredAt}</th>
                  <th className="px-3 py-2">{copy.columns.outcome}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-asquare-border">
                {load.entries.map((entry) => (
                  <tr key={entry.id}>
                    <td className="px-3 py-2 font-medium text-primary">
                      {entry.actionCode}
                    </td>
                    <td className="px-3 py-2 text-muted">{entry.actorKind}</td>
                    <td className="px-3 py-2 text-muted">
                      {formatWhen(entry.occurredAt)}
                    </td>
                    <td className="px-3 py-2 text-muted">
                      {entry.denied ? copy.denied : copy.succeeded}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
        <div className="flex justify-end">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
          >
            {copy.close}
          </button>
        </div>
      </div>
    </Modal>
  );
}
