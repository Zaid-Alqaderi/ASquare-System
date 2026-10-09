"use client";

import { useCallback, useEffect, useState } from "react";
import { MdEventBusy } from "react-icons/md";
import { Badge, Panel } from "@/shared/components/ui";
import { api, describeApiError } from "@/shared/lib/api";
import type {
  LeaveListResult,
  LeaveListScope,
  LeaveRequestDetail,
  LeaveRequestSummary,
} from "@/shared/lib/api";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  canReviewLeaveRequests,
  isCeo,
  isGlobalAdministration,
} from "@/shared/lib/authorization";
import { LEAVE_STATUS_LABEL, LEAVE_STATUS_TONE } from "../utils/leave-status.utils";
import { LeaveRequestDetailDrawer } from "./LeaveRequestDetailDrawer";
import { LeaveRequestFormDialog } from "./LeaveRequestFormDialog";

const PAGE_SIZE = 25;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

const SCOPE_LABEL: Record<LeaveListScope, string> = {
  mine: "My requests",
  pendingApproval: "Pending my approval",
  all: "All",
};

/**
 * Leave: submit a request and track it through HOD -> Administration -> CEO approval. Approved leave is read by
 * other employee-selection UIs (see `useLeaveAvailability`) so an employee on approved leave is excluded there -
 * this page itself only manages the requests.
 */
export default function Leave() {
  const permissions = useEffectivePermissions();
  const canReview = canReviewLeaveRequests(permissions);
  const canSeeAll = isCeo(permissions) || isGlobalAdministration(permissions);
  // The CEO can't submit leave requests and is the top of the approval chain, so there's only
  // one relevant list for them - every request - and no tabs are needed to pick between views.
  const isCeoAccount = isCeo(permissions);
  const availableScopes: LeaveListScope[] = isCeoAccount
    ? []
    : [
        "mine",
        ...(canReview ? (["pendingApproval"] as const) : []),
        ...(canSeeAll ? (["all"] as const) : []),
      ];

  const [scope, setScope] = useState<LeaveListScope>(
    isCeoAccount ? "all" : "mine",
  );
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<LeaveListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [opening, setOpening] = useState<string | null>(null);
  const [selected, setSelected] = useState<LeaveRequestDetail | null>(null);
  const [creating, setCreating] = useState(false);

  useEffect(() => {
    setPage(1);
    setResult(null);
  }, [scope]);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    api.leave
      .list({ scope, page, pageSize: PAGE_SIZE }, controller.signal)
      .then((data) => {
        setResult(data);
        setError(null);
      })
      .catch((caught) => {
        if (isAbort(caught)) return;
        setError(
          describeApiError(caught, "Leave requests could not be loaded."),
        );
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [scope, page, reloadKey]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  const open = async (item: LeaveRequestSummary) => {
    setOpening(item.id);
    setError(null);
    try {
      setSelected(await api.leave.byId(item.id));
    } catch (caught) {
      setError(
        describeApiError(caught, "The leave request could not be opened."),
      );
    } finally {
      setOpening(null);
    }
  };

  const onChanged = useCallback(
    (detail: LeaveRequestDetail) => {
      setSelected(detail);
      reload();
    },
    [reload],
  );

  const totalPages = result
    ? Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    : 1;

  return (
    <div className="space-y-6">
      <Panel
        title="Leave"
        sub={
          isCeoAccount
            ? "Review leave requests escalated to you for final approval."
            : "Request leave and track its approval through HOD, Administration and CEO."
        }
        action={
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={reload}
              className="text-xs font-semibold text-asquare-accent hover:underline"
            >
              Refresh
            </button>
            {!isCeoAccount && (
              <button
                type="button"
                onClick={() => setCreating(true)}
                className="rounded-lg bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-on-primary hover:bg-asquare-primary-600"
              >
                Request leave
              </button>
            )}
          </div>
        }
      >
        <div className="p-6">
          {availableScopes.length > 1 && (
            <div className="mb-4 flex flex-wrap gap-2">
              {availableScopes.map((value) => (
                <button
                  key={value}
                  type="button"
                  onClick={() => setScope(value)}
                  aria-pressed={scope === value}
                  className={
                    scope === value
                      ? "rounded-full bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-on-primary"
                      : "rounded-full border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10"
                  }
                >
                  {SCOPE_LABEL[value]}
                </button>
              ))}
            </div>
          )}

          {error && (
            <div className="mb-3">
              <Notice
                tone="error"
                action={
                  <button
                    type="button"
                    onClick={reload}
                    className="font-semibold underline"
                  >
                    Retry
                  </button>
                }
              >
                {error}
              </Notice>
            </div>
          )}

          <div className="overflow-x-auto">
            <table className="w-full min-w-[640px]">
              <thead className="table-head">
                <tr>
                  <th className="px-5 py-3">Type</th>
                  <th>Dates</th>
                  <th>Status</th>
                  <th>Submitted</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {loading && !result && (
                  <tr>
                    <td
                      colSpan={5}
                      className="px-5 py-8 text-center text-xs text-subtle"
                    >
                      Loading leave requests...
                    </td>
                  </tr>
                )}
                {result && result.items.length === 0 && !loading && (
                  <tr>
                    <td colSpan={5} className="px-5 py-16">
                      <div className="flex flex-col items-center gap-2 text-center">
                        <MdEventBusy className="text-3xl text-subtle" />
                        <p className="text-sm font-semibold text-primary">
                          No leave requests
                        </p>
                        <p className="text-xs text-muted">
                          {isCeoAccount
                            ? "Nothing has been submitted yet."
                            : scope === "mine"
                              ? "You haven't requested any leave yet."
                              : "Nothing needs your attention right now."}
                        </p>
                      </div>
                    </td>
                  </tr>
                )}
                {result?.items.map((item) => (
                  <tr key={item.id} className="border-b border-asquare-border">
                    <td className="px-5 py-4 font-semibold text-primary">
                      {item.leaveType}
                    </td>
                    <td className="text-xs text-muted">
                      {item.startDate} &rarr; {item.endDate}
                    </td>
                    <td>
                      <Badge tone={LEAVE_STATUS_TONE[item.status]} dot>
                        {LEAVE_STATUS_LABEL[item.status]}
                      </Badge>
                    </td>
                    <td className="text-xs text-muted">
                      {formatInstant(item.createdAt)}
                    </td>
                    <td className="pr-5 text-right">
                      <button
                        type="button"
                        disabled={opening !== null}
                        onClick={() => void open(item)}
                        className="rounded border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50"
                      >
                        {opening === item.id ? "Opening..." : "Open"}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {result && result.totalCount > result.pageSize && (
            <div className="mt-4 flex items-center justify-between text-xs text-muted">
              <button
                type="button"
                disabled={page <= 1 || loading}
                onClick={() => setPage((current) => current - 1)}
                className="rounded border border-asquare-input px-3 py-1.5 font-semibold disabled:opacity-50"
              >
                Previous
              </button>
              <span>
                Page {result.page} of {totalPages}
              </span>
              <button
                type="button"
                disabled={page >= totalPages || loading}
                onClick={() => setPage((current) => current + 1)}
                className="rounded border border-asquare-input px-3 py-1.5 font-semibold disabled:opacity-50"
              >
                Next
              </button>
            </div>
          )}
        </div>
      </Panel>

      {selected && (
        <LeaveRequestDetailDrawer
          key={selected.id}
          initial={selected}
          onClose={() => setSelected(null)}
          onChanged={onChanged}
        />
      )}

      {creating && (
        <LeaveRequestFormDialog
          onClose={() => setCreating(false)}
          onSaved={(detail) => {
            setCreating(false);
            onChanged(detail);
          }}
        />
      )}
    </div>
  );
}
