"use client";

import { useEffect, useState } from "react";
import { Badge, type BadgeTone } from "@/shared/components/ui";
import { api, describeApiError } from "@/shared/lib/api";
import type { SecretCredentialDetail, SecretStatus } from "@/shared/lib/api";
import { SECRET_MANAGEMENT_CONTENT } from "../content";
import { Modal, secondaryButtonClass } from "./ui";

type Load =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; detail: SecretCredentialDetail };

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

export function CredentialDetailDialog({
  credentialId,
  onClose,
}: {
  credentialId: string;
  onClose: () => void;
}) {
  const copy = SECRET_MANAGEMENT_CONTENT;
  const [load, setLoad] = useState<Load>({ status: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    setLoad({ status: "loading" });
    api.secrets
      .get(credentialId, controller.signal)
      .then((detail) => setLoad({ status: "ready", detail }))
      .catch((error: unknown) => {
        if (error instanceof DOMException && error.name === "AbortError")
          return;
        setLoad({
          status: "error",
          message: describeApiError(error, "Details could not be loaded."),
        });
      });
    return () => controller.abort();
  }, [credentialId]);

  return (
    <Modal title={copy.detailDialog.title} onClose={onClose}>
      <div className="space-y-4">
        {load.status === "loading" ? (
          <p className="text-sm text-muted">…</p>
        ) : null}
        {load.status === "error" ? (
          <p role="alert" className="text-xs text-asquare-destructive">
            {load.message}
          </p>
        ) : null}
        {load.status === "ready" ? (
          <>
            <dl className="grid gap-4 sm:grid-cols-2">
              <div>
                <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
                  {copy.detailDialog.clientId}
                </dt>
                <dd className="mt-1 break-all font-mono text-xs text-primary">
                  {load.detail.clientId}
                </dd>
              </div>
              <div>
                <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
                  {copy.columns.status}
                </dt>
                <dd className="mt-1">
                  <Badge tone={STATUS_TONE[load.detail.status]} dot>
                    {copy.statusLabels[load.detail.status]}
                  </Badge>
                </dd>
              </div>
              <div>
                <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
                  {copy.columns.createdAt}
                </dt>
                <dd className="mt-1 text-xs text-primary">
                  {formatWhen(load.detail.createdAt)}
                </dd>
              </div>
              <div>
                <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
                  {copy.columns.lastRotated}
                </dt>
                <dd className="mt-1 text-xs text-primary">
                  {formatWhen(load.detail.lastRotatedAt)}
                </dd>
              </div>
              {load.detail.expiresAt ? (
                <div>
                  <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted">
                    {copy.createDialog.expiresAt}
                  </dt>
                  <dd className="mt-1 text-xs text-primary">
                    {formatWhen(load.detail.expiresAt)}
                  </dd>
                </div>
              ) : null}
            </dl>
            {load.detail.notes ? (
              <p className="rounded-lg border border-asquare-border bg-asquare-muted p-3 text-xs text-muted">
                {load.detail.notes}
              </p>
            ) : null}
            <div>
              <h3 className="text-xs font-semibold uppercase tracking-wider text-muted">
                {copy.detailDialog.versions}
              </h3>
              <ul className="mt-2 space-y-2">
                {load.detail.versions.map((version) => (
                  <li
                    key={version.id}
                    className="flex items-center justify-between rounded-lg border border-asquare-border px-3 py-2 text-xs"
                  >
                    <span className="font-mono text-primary">
                      {copy.detailDialog.versionLabel(version.versionNumber)} —{" "}
                      {version.secretPrefix}••••••••
                    </span>
                    <Badge tone={STATUS_TONE[version.status]} dot>
                      {copy.statusLabels[version.status]}
                    </Badge>
                  </li>
                ))}
              </ul>
            </div>
          </>
        ) : null}
        <div className="flex justify-end">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
          >
            {copy.detailDialog.close}
          </button>
        </div>
      </div>
    </Modal>
  );
}
