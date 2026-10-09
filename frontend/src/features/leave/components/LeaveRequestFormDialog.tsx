"use client";

import { useState } from "react";
import { api, describeApiError, LEAVE_TYPES } from "@/shared/lib/api";
import type { LeaveRequestDetail, LeaveType } from "@/shared/lib/api";
import { Modal } from "@/shared/components/data-panels/Modal";
import { Notice } from "@/shared/components/data-panels/Notice";

type LeaveForm = {
  leaveType: LeaveType;
  startDate: string;
  endDate: string;
  reason: string;
};

function emptyForm(): LeaveForm {
  return { leaveType: "Annual", startDate: "", endDate: "", reason: "" };
}

function validate(form: LeaveForm): string | null {
  if (!form.startDate) return "Start date is required.";
  if (!form.endDate) return "End date is required.";
  if (form.endDate < form.startDate)
    return "End date must not be before start date.";
  return null;
}

export function LeaveRequestFormDialog({
  resubmit,
  onClose,
  onSaved,
}: {
  resubmit?: { leaveRequestId: string; rowVersion: string; initial: LeaveForm };
  onClose: () => void;
  onSaved: (detail: LeaveRequestDetail) => void;
}) {
  const [form, setForm] = useState<LeaveForm>(resubmit?.initial ?? emptyForm());
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const save = async () => {
    const problem = validate(form);
    if (problem) {
      setError(problem);
      return;
    }

    setSaving(true);
    setError(null);
    try {
      const body = {
        leaveType: form.leaveType,
        startDate: form.startDate,
        endDate: form.endDate,
        reason: form.reason.trim() || null,
      };
      const detail = resubmit
        ? await api.leave.resubmit(resubmit.leaveRequestId, {
            rowVersion: resubmit.rowVersion,
            ...body,
          })
        : await api.leave.create(body);
      onSaved(detail);
    } catch (caught) {
      setError(
        describeApiError(caught, "The leave request could not be saved."),
      );
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      title={resubmit ? "Resubmit leave request" : "Request leave"}
      onClose={onClose}
    >
      <div className="mt-4 space-y-4 text-xs">
        {error && <Notice tone="error">{error}</Notice>}

        <div>
          <label className="mb-1 block font-medium text-primary">
            Leave type
          </label>
          <select
            value={form.leaveType}
            onChange={(event) =>
              setForm({ ...form, leaveType: event.target.value as LeaveType })
            }
            className="w-full rounded-lg border border-asquare-input bg-transparent px-3 py-2"
          >
            {LEAVE_TYPES.map((type) => (
              <option key={type} value={type}>
                {type}
              </option>
            ))}
          </select>
        </div>

        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className="mb-1 block font-medium text-primary">
              Start date
            </label>
            <input
              type="date"
              value={form.startDate}
              onChange={(event) =>
                setForm({ ...form, startDate: event.target.value })
              }
              className="w-full rounded-lg border border-asquare-input bg-transparent px-3 py-2"
            />
          </div>
          <div>
            <label className="mb-1 block font-medium text-primary">
              End date
            </label>
            <input
              type="date"
              value={form.endDate}
              onChange={(event) =>
                setForm({ ...form, endDate: event.target.value })
              }
              className="w-full rounded-lg border border-asquare-input bg-transparent px-3 py-2"
            />
          </div>
        </div>

        <div>
          <label className="mb-1 block font-medium text-primary">
            Reason
          </label>
          <textarea
            value={form.reason}
            onChange={(event) =>
              setForm({ ...form, reason: event.target.value })
            }
            rows={3}
            className="w-full rounded-lg border border-asquare-input bg-transparent px-3 py-2"
          />
        </div>

        <div className="flex justify-end gap-2 pt-2">
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg border border-asquare-input px-4 py-2 font-semibold text-primary hover:bg-asquare-primary/10"
          >
            Cancel
          </button>
          <button
            type="button"
            disabled={saving}
            onClick={() => void save()}
            className="rounded-lg bg-asquare-primary px-4 py-2 font-semibold text-on-primary hover:bg-asquare-primary-600 disabled:opacity-50"
          >
            {saving ? "Saving..." : resubmit ? "Resubmit" : "Submit request"}
          </button>
        </div>
      </div>
    </Modal>
  );
}
