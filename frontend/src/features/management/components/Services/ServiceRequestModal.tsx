"use client";

import { useState } from "react";
import { Badge } from "@/shared/components/ui";
import {
  api,
  describeApiError,
  isStaleVersionError,
  SERVICE_REQUEST_STATUSES,
} from "@/shared/lib/api";
import type {
  ServiceRequestDetail,
  ServiceRequestStatus,
  SubmissionFile,
} from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import {
  formatBytes,
  formatInstant,
} from "@/shared/components/data-panels/format";
import { seededDepartmentLabel } from "@/shared/components/data-panels/departments";
import { saveBlob } from "@/features/files/components/Repository/files.utils";
import {
  labelOfStatus,
  scanLabel,
  scanTone,
  statusLabel,
  statusTone,
} from "./service-requests.utils";

const inputClass =
  "mt-1 w-full rounded-lg border border-asquare-border-strong bg-asquare-panel p-2 text-xs text-primary outline-none focus:border-asquare-primary";

function Field({ label, value }: { label: string; value: string | null }) {
  return (
    <div>
      <dt className="text-subtle">{label}</dt>
      <dd className="mt-0.5 break-words font-medium text-primary">
        {value || "-"}
      </dd>
    </div>
  );
}

export function ServiceRequestModal({
  initial,
  canChangeStatus,
  onClose,
  onChanged,
}: {
  initial: ServiceRequestDetail;
  canChangeStatus: boolean;
  onClose: () => void;
  onChanged: (detail: ServiceRequestDetail) => void;
}) {
  const [detail, setDetail] = useState(initial);
  const [nextStatus, setNextStatus] = useState<ServiceRequestStatus | "">("");
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const accept = (updated: ServiceRequestDetail) => {
    setDetail(updated);
    onChanged(updated);
  };

  const changeStatus = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!nextStatus || !reason.trim()) return;
    setBusy("status");
    setError(null);
    setNotice(null);
    try {
      accept(
        await api.submissions.serviceRequests.changeStatus(detail.id, {
          status: nextStatus,
          reason,
          expectedWorkflowVersion: detail.workflowVersion,
        }),
      );
      setNotice(`Status changed to ${statusLabel[nextStatus]}.`);
      setNextStatus("");
      setReason("");
    } catch (caught) {
      setError(describeApiError(caught, "The status could not be changed."));
      if (isStaleVersionError(caught)) {
        // Pick up the new workflowVersion so the next attempt is valid.
        try {
          const fresh = await api.submissions.serviceRequests.byId(detail.id);
          if (fresh) accept(fresh);
        } catch {
          /* keep the message already on screen */
        }
      }
    } finally {
      setBusy(null);
    }
  };

  const download = async (file: SubmissionFile) => {
    setBusy(`file:${file.id}`);
    setError(null);
    try {
      const result = await api.submissions.serviceRequests.downloadAttachment(
        detail.id,
        file.id,
      );
      saveBlob(result.blob, result.fileName ?? file.fileName);
    } catch (caught) {
      setError(
        describeApiError(caught, "The attachment could not be downloaded."),
      );
    } finally {
      setBusy(null);
    }
  };

  const options = SERVICE_REQUEST_STATUSES.filter(
    (status) => status !== detail.status,
  );

  return (
    <Modal
      wide
      onClose={onClose}
      title={
        <span className="flex flex-wrap items-center gap-2">
          {detail.requestTitle}
          <Badge tone={statusTone[detail.status]} dot>
            {statusLabel[detail.status]}
          </Badge>
        </span>
      }
    >
      <div className="mt-4 space-y-5 text-xs">
        {error && <Notice tone="error">{error}</Notice>}
        {notice && <Notice tone="info">{notice}</Notice>}

        <dl className="grid gap-4 sm:grid-cols-2">
          <Field label="Reference" value={detail.referenceCode} />
          <Field label="Received" value={formatInstant(detail.createdAt)} />
          <Field label="Requester" value={detail.requesterName} />
          <Field label="Email" value={detail.email} />
          <Field label="Phone" value={detail.phone} />
          <Field label="Organization" value={detail.organization} />
          <Field
            label="Department"
            value={seededDepartmentLabel(detail.departmentId)}
          />
          <Field label="Service" value={detail.serviceTitle} />
          <Field label="Preferred timeline" value={detail.preferredTimeline} />
          <Field label="Budget range" value={detail.budgetRange} />
        </dl>

        <div>
          <h3 className="text-subtle">Description</h3>
          <p className="mt-1 whitespace-pre-wrap rounded-lg border border-asquare-border bg-asquare-muted p-3 text-primary">
            {detail.detailedDescription}
          </p>
        </div>

        <div>
          <h3 className="mb-2 font-semibold text-primary">Attachments</h3>
          {detail.attachments.length === 0 ? (
            <p className="text-subtle">The requester attached no files.</p>
          ) : (
            <ul className="space-y-2">
              {detail.attachments.map((file) => {
                const clean = file.scanStatus === "Clean";
                return (
                  <li
                    key={file.id}
                    className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-asquare-border p-2.5"
                  >
                    <span className="min-w-0">
                      <span className="block truncate font-medium text-primary">
                        {file.fileName}
                      </span>
                      <span className="text-subtle">
                        {formatBytes(file.sizeBytes)}
                      </span>
                    </span>
                    <span className="flex items-center gap-2">
                      <Badge tone={scanTone[file.scanStatus]}>
                        {scanLabel[file.scanStatus]}
                      </Badge>
                      <button
                        type="button"
                        disabled={!clean || busy !== null}
                        title={
                          clean
                            ? undefined
                            : "Only files that passed the malware scan can be downloaded."
                        }
                        onClick={() => void download(file)}
                        className="rounded border border-asquare-input px-3 py-1.5 font-semibold text-primary hover:bg-asquare-primary/10 disabled:cursor-not-allowed disabled:opacity-50"
                      >
                        {busy === `file:${file.id}`
                          ? "Downloading..."
                          : "Download"}
                      </button>
                    </span>
                  </li>
                );
              })}
            </ul>
          )}
        </div>

        {canChangeStatus ? <form
          onSubmit={changeStatus}
          className="rounded-xl border border-asquare-border bg-asquare-muted p-4"
        >
          <h3 className="mb-2 font-semibold text-primary">Change status</h3>
          <div className="grid gap-3 sm:grid-cols-[200px_1fr_auto] sm:items-end">
            <label className="font-medium text-primary">
              New status
              <select
                required
                value={nextStatus}
                onChange={(event) =>
                  setNextStatus(event.target.value as ServiceRequestStatus | "")
                }
                className={inputClass}
              >
                <option value="">Choose...</option>
                {options.map((status) => (
                  <option key={status} value={status}>
                    {statusLabel[status]}
                  </option>
                ))}
              </select>
            </label>
            <label className="font-medium text-primary">
              Reason
              <input
                required
                maxLength={1000}
                value={reason}
                onChange={(event) => setReason(event.target.value)}
                className={inputClass}
              />
            </label>
            <button
              type="submit"
              disabled={!nextStatus || !reason.trim() || busy !== null}
              className="rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-50"
            >
              {busy === "status" ? "Saving..." : "Update"}
            </button>
          </div>
        </form> : null}

        <div>
          <h3 className="mb-2 font-semibold text-primary">History</h3>
          {detail.statusHistory.length === 0 ? (
            <p className="text-subtle">No status changes yet.</p>
          ) : (
            <ol className="space-y-2">
              {detail.statusHistory.map((entry) => (
                <li
                  key={entry.id}
                  className="rounded-lg border border-asquare-border p-2.5"
                >
                  <p className="text-primary">
                    <span className="font-semibold">
                      {entry.previousStatus
                        ? labelOfStatus(entry.previousStatus)
                        : "Received"}
                    </span>
                    {" -> "}
                    <span className="font-semibold">
                      {labelOfStatus(entry.newStatus)}
                    </span>
                  </p>
                  <p className="text-subtle">
                    {formatInstant(entry.changedAt)} -{" "}
                    {entry.reviewerDisplayName ?? entry.reviewerSubject}
                  </p>
                  {entry.reason && (
                    <p className="mt-1 text-muted">{entry.reason}</p>
                  )}
                </li>
              ))}
            </ol>
          )}
        </div>
      </div>
    </Modal>
  );
}
