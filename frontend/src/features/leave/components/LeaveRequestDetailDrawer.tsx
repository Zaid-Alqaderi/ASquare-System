"use client";

import { useState } from "react";
import { Badge } from "@/shared/components/ui";
import {
  api,
  CONFLICT_MESSAGE,
  describeApiError,
  isStaleVersionError,
} from "@/shared/lib/api";
import type { LeaveDecisionAction, LeaveRequestDetail } from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import {
  LEAVE_DECISION_LABEL,
  LEAVE_DECISION_TONE,
  LEAVE_STAGE_LABEL,
  LEAVE_STATUS_LABEL,
  LEAVE_STATUS_TONE,
} from "../utils/leave-status.utils";
import { LeaveRequestFormDialog } from "./LeaveRequestFormDialog";

function Field({ label, value }: { label: string; value: string | null }) {
  return (
    <div>
      <dt className="text-subtle">{label}</dt>
      <dd className="mt-0.5 whitespace-pre-wrap break-words font-medium text-primary">
        {value || "-"}
      </dd>
    </div>
  );
}

type Busy = "approve" | "reject" | "changes" | "cancel" | null;

export function LeaveRequestDetailDrawer({
  initial,
  onClose,
  onChanged,
}: {
  initial: LeaveRequestDetail;
  onClose: () => void;
  onChanged: (detail: LeaveRequestDetail) => void;
}) {
  const [request, setRequest] = useState(initial);
  const [busy, setBusy] = useState<Busy>(null);
  const [comment, setComment] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [resubmitting, setResubmitting] = useState(false);

  const accept = (updated: LeaveRequestDetail) => {
    setRequest(updated);
    onChanged(updated);
  };

  const refresh = async () => {
    try {
      accept(await api.leave.byId(request.id));
    } catch {
      /* keep the message already on screen */
    }
  };

  const decide = async (decision: LeaveDecisionAction, busyKey: Busy) => {
    setBusy(busyKey);
    setError(null);
    setNotice(null);
    try {
      accept(
        await api.leave.decide(request.id, {
          rowVersion: request.rowVersion,
          decision,
          comment: comment.trim() || null,
        }),
      );
      setComment("");
      setNotice("Decision recorded.");
    } catch (caught) {
      if (isStaleVersionError(caught)) {
        setError(CONFLICT_MESSAGE);
        await refresh();
      } else {
        setError(
          describeApiError(caught, "The decision could not be recorded."),
        );
      }
    } finally {
      setBusy(null);
    }
  };

  const cancel = async () => {
    setBusy("cancel");
    setError(null);
    setNotice(null);
    try {
      accept(await api.leave.cancel(request.id, request.rowVersion));
      setNotice("Leave request cancelled.");
    } catch (caught) {
      if (isStaleVersionError(caught)) {
        setError(CONFLICT_MESSAGE);
        await refresh();
      } else {
        setError(
          describeApiError(caught, "The request could not be cancelled."),
        );
      }
    } finally {
      setBusy(null);
    }
  };

  if (resubmitting) {
    return (
      <LeaveRequestFormDialog
        resubmit={{
          leaveRequestId: request.id,
          rowVersion: request.rowVersion,
          initial: {
            leaveType: request.leaveType,
            startDate: request.startDate,
            endDate: request.endDate,
            reason: request.reason ?? "",
          },
        }}
        onClose={() => setResubmitting(false)}
        onSaved={(updated) => {
          accept(updated);
          setResubmitting(false);
          setNotice("Leave request resubmitted.");
        }}
      />
    );
  }

  return (
    <Modal
      onClose={onClose}
      title={
        <span className="flex flex-wrap items-center gap-2">
          {request.leaveType} leave
          <Badge tone={LEAVE_STATUS_TONE[request.status]} dot>
            {LEAVE_STATUS_LABEL[request.status]}
          </Badge>
        </span>
      }
    >
      <div className="mt-4 space-y-5 text-xs">
        {error && <Notice tone="error">{error}</Notice>}
        {notice && <Notice tone="info">{notice}</Notice>}

        <dl className="grid gap-4 sm:grid-cols-2">
          <Field label="Dates" value={`${request.startDate} → ${request.endDate}`} />
          <Field label="Submitted" value={formatInstant(request.createdAt)} />
          {request.reason && <Field label="Reason" value={request.reason} />}
          {request.cancelledAt && (
            <Field label="Cancelled" value={formatInstant(request.cancelledAt)} />
          )}
        </dl>

        <section>
          <h3 className="mb-2 font-semibold text-primary">
            Approval progress
          </h3>
          <ul className="space-y-2">
            {request.approvalSteps.map((step) => (
              <li
                key={step.id}
                className="flex items-center justify-between rounded-lg border border-asquare-border p-2.5"
              >
                <span className="font-medium text-primary">
                  {LEAVE_STAGE_LABEL[step.stage]}
                </span>
                <span className="flex items-center gap-2 text-subtle">
                  <Badge tone={LEAVE_DECISION_TONE[step.decision]} dot>
                    {LEAVE_DECISION_LABEL[step.decision]}
                  </Badge>
                  {step.decidedAt && <span>{formatInstant(step.decidedAt)}</span>}
                </span>
              </li>
            ))}
          </ul>
        </section>

        {request.canDecide && (
          <section className="space-y-2">
            <h3 className="font-semibold text-primary">Your decision</h3>
            <textarea
              value={comment}
              onChange={(event) => setComment(event.target.value)}
              rows={2}
              placeholder="Optional comment"
              className="w-full rounded-lg border border-asquare-input bg-transparent px-3 py-2"
            />
            <div className="flex flex-wrap gap-2">
              <button
                type="button"
                disabled={busy !== null}
                onClick={() => void decide("Approved", "approve")}
                className="rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-50"
              >
                {busy === "approve" ? "Approving..." : "Approve"}
              </button>
              <button
                type="button"
                disabled={busy !== null}
                onClick={() => void decide("ChangesRequested", "changes")}
                className="rounded-lg border border-asquare-input px-4 py-2 font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50"
              >
                {busy === "changes" ? "Sending..." : "Request changes"}
              </button>
              <button
                type="button"
                disabled={busy !== null}
                onClick={() => void decide("Rejected", "reject")}
                className="rounded-lg border border-asquare-destructive/40 px-4 py-2 font-semibold text-asquare-destructive hover:bg-asquare-destructive/10 disabled:opacity-50"
              >
                {busy === "reject" ? "Rejecting..." : "Reject"}
              </button>
            </div>
          </section>
        )}

        {(request.canResubmit || request.canCancel) && (
          <div className="flex flex-wrap gap-2 border-t border-asquare-border pt-4">
            {request.canResubmit && (
              <button
                type="button"
                onClick={() => setResubmitting(true)}
                className="rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600"
              >
                Edit &amp; resubmit
              </button>
            )}
            {request.canCancel && (
              <button
                type="button"
                disabled={busy !== null}
                onClick={() => void cancel()}
                className="rounded-lg border border-asquare-input px-4 py-2 font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50"
              >
                {busy === "cancel" ? "Cancelling..." : "Cancel request"}
              </button>
            )}
          </div>
        )}
      </div>
    </Modal>
  );
}
