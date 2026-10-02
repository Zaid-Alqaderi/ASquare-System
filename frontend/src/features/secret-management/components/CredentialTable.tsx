"use client";

import { Badge, type BadgeTone } from "@/shared/components/ui";
import type { SecretCredentialSummary, SecretStatus } from "@/shared/lib/api";
import { SECRET_MANAGEMENT_CONTENT } from "../content";
import { dangerButtonClass, secondaryButtonClass } from "./ui";

const STATUS_TONE: Record<SecretStatus, BadgeTone> = {
  Active: "green",
  Revoked: "red",
  Expired: "amber",
};

function formatWhen(value: string | null) {
  if (!value) return SECRET_MANAGEMENT_CONTENT.never;
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
}

export function CredentialTable({
  credentials,
  busyId,
  onView,
  onRotate,
  onRevoke,
  onAudit,
}: {
  credentials: SecretCredentialSummary[];
  busyId: string | null;
  onView: (credential: SecretCredentialSummary) => void;
  onRotate: (credential: SecretCredentialSummary) => void;
  /** Omit for Internal / Workers — those identities cannot be revoked from this UI. */
  onRevoke?: (credential: SecretCredentialSummary) => void;
  onAudit: (credential: SecretCredentialSummary) => void;
}) {
  const copy = SECRET_MANAGEMENT_CONTENT;

  if (credentials.length === 0) {
    return (
      <p className="rounded-xl border border-asquare-border bg-asquare-panel p-8 text-center text-sm text-muted">
        {copy.empty}
      </p>
    );
  }

  return (
    <div className="overflow-x-auto rounded-xl border border-asquare-border">
      <table className="w-full min-w-[820px] text-left text-sm">
        <thead className="bg-asquare-muted text-[11px] font-semibold uppercase tracking-wider text-muted">
          <tr>
            <th className="px-4 py-3">{copy.columns.name}</th>
            <th className="px-4 py-3">{copy.columns.status}</th>
            <th className="px-4 py-3">{copy.columns.secret}</th>
            <th className="px-4 py-3">{copy.columns.owner}</th>
            <th className="px-4 py-3">{copy.columns.createdAt}</th>
            <th className="px-4 py-3">{copy.columns.lastRotated}</th>
            <th className="px-4 py-3 text-right">{copy.columns.actions}</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-asquare-border bg-asquare-panel">
          {credentials.map((credential) => {
            const busy = busyId === credential.id;
            const active = credential.status === "Active";
            return (
              <tr key={credential.id} className="align-top">
                <td className="max-w-xs px-4 py-3">
                  <button
                    type="button"
                    className="text-left font-semibold text-primary hover:underline"
                    onClick={() => onView(credential)}
                  >
                    {credential.name}
                  </button>
                  {credential.description ? (
                    <p className="mt-0.5 line-clamp-2 text-xs text-muted">
                      {credential.description}
                    </p>
                  ) : null}
                </td>
                <td className="px-4 py-3">
                  <Badge tone={STATUS_TONE[credential.status]} dot>
                    {copy.statusLabels[credential.status]}
                  </Badge>
                </td>
                <td className="px-4 py-3 font-mono text-xs text-muted">
                  {credential.activeSecretPrefix
                    ? `${credential.activeSecretPrefix}••••••••`
                    : "—"}
                </td>
                <td className="px-4 py-3 text-xs text-muted">
                  {credential.consumer ?? "—"}
                </td>
                <td className="px-4 py-3 text-xs text-muted">
                  {formatWhen(credential.createdAt)}
                </td>
                <td className="px-4 py-3 text-xs text-muted">
                  {formatWhen(credential.lastRotatedAt)}
                </td>
                <td className="px-4 py-3">
                  <div className="flex flex-wrap justify-end gap-2">
                    <button
                      type="button"
                      className={secondaryButtonClass}
                      disabled={busy}
                      onClick={() => onAudit(credential)}
                    >
                      {copy.actions.auditHistory}
                    </button>
                    <button
                      type="button"
                      className={secondaryButtonClass}
                      disabled={busy || !active}
                      onClick={() => onRotate(credential)}
                    >
                      {copy.actions.rotate}
                    </button>
                    {onRevoke ? (
                      <button
                        type="button"
                        className={dangerButtonClass}
                        disabled={busy || !active}
                        onClick={() => onRevoke(credential)}
                      >
                        {copy.actions.revoke}
                      </button>
                    ) : null}
                  </div>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
