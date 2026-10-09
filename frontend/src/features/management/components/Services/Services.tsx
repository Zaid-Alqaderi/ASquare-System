"use client";

import { useCallback, useEffect, useState } from "react";
import { Badge, ForbiddenPage, Panel } from "@/shared/components/ui";
import {
  api,
  describeApiError,
  SERVICE_REQUEST_STATUSES,
} from "@/shared/lib/api";
import type {
  ServiceRequestDetail,
  ServiceRequestListItem,
  ServiceRequestListResult,
  ServiceRequestStatus,
} from "@/shared/lib/api";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import {
  SEEDED_DEPARTMENTS,
  seededDepartmentLabel,
} from "@/shared/components/data-panels/departments";
import { ServiceRequestModal } from "./ServiceRequestModal";
import { statusLabel, statusTone } from "./service-requests.utils";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  canChangeSubmissionStatus,
  canReviewSubmissions,
  headDepartmentIds,
  isAdministrationCommitteeMember,
  isCeo,
  isGlobalAdministration,
} from "@/shared/lib/authorization";

const PAGE_SIZE = 25;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

/** Service requests that visitors submitted through the public website. */
export default function Services() {
  const permissions = useEffectivePermissions();
  const canView = canReviewSubmissions(permissions);
  const isUnrestrictedReviewer =
    isCeo(permissions) ||
    isGlobalAdministration(permissions) ||
    isAdministrationCommitteeMember(permissions);
  const headDepartments = headDepartmentIds(permissions);
  const filterDepartments = isUnrestrictedReviewer
    ? SEEDED_DEPARTMENTS
    : SEEDED_DEPARTMENTS.filter((department) =>
        headDepartments.has(department.id),
      );
  const [departmentId, setDepartmentId] = useState<string | null>(null);
  const [status, setStatus] = useState<ServiceRequestStatus | "">("");
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<ServiceRequestListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [opening, setOpening] = useState<string | null>(null);
  const [selected, setSelected] = useState<ServiceRequestDetail | null>(null);

  useEffect(() => {
    if (!canView) return;
    const controller = new AbortController();
    setLoading(true);
    api.submissions.serviceRequests
      .list(
        {
          page,
          pageSize: PAGE_SIZE,
          status,
          departmentId: departmentId ?? undefined,
        },
        controller.signal,
      )
      .then((data) => {
        setResult(data);
        setError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught))
          setError(
            describeApiError(caught, "Service requests could not be loaded."),
          );
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [canView, page, status, departmentId, reloadKey]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  const open = async (item: ServiceRequestListItem) => {
    setOpening(item.id);
    setError(null);
    try {
      const detail = await api.submissions.serviceRequests.byId(item.id);
      if (detail) setSelected(detail);
      else {
        setError("This request no longer exists or is not visible to you.");
        reload();
      }
    } catch (caught) {
      setError(describeApiError(caught, "The request could not be opened."));
    } finally {
      setOpening(null);
    }
  };

  const patchRow = useCallback((detail: ServiceRequestDetail) => {
    setSelected(detail);
    setResult((current) =>
      current
        ? {
            ...current,
            items: current.items.map((item) =>
              item.id === detail.id ? { ...item, status: detail.status } : item,
            ),
          }
        : current,
    );
  }, []);

  const totalPages = result
    ? Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    : 1;

  if (permissions === null) {
    return (
      <p
        role="status"
        className="rounded-xl border border-asquare-border bg-asquare-panel p-6 text-sm text-muted"
      >
        Checking access…
      </p>
    );
  }

  if (!canView) {
    return (
      <ForbiddenPage message="Only the CEO, global Administration, the Administration Committee, or your department's head may review service requests." />
    );
  }

  return (
    <div className="space-y-6">
      <Panel
        title="Service Requests"
        sub="Requests submitted through the public website. Open one to read it, download attachments and update its status."
        action={
          <button
            type="button"
            onClick={reload}
            className="text-xs font-semibold text-asquare-accent hover:underline"
          >
            Refresh
          </button>
        }
      >
        <div className="p-6">
          {filterDepartments.length > 1 && (
            <div className="mb-4 flex flex-wrap gap-2">
              <button
                type="button"
                onClick={() => {
                  setDepartmentId(null);
                  setPage(1);
                }}
                aria-pressed={departmentId === null}
                className={
                  departmentId === null
                    ? "rounded-full bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-on-primary"
                    : "rounded-full border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10"
                }
              >
                All departments
              </button>
              {filterDepartments.map((department) => (
                <button
                  key={department.id}
                  type="button"
                  onClick={() => {
                    setDepartmentId(department.id);
                    setPage(1);
                  }}
                  aria-pressed={departmentId === department.id}
                  className={
                    departmentId === department.id
                      ? "rounded-full bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-on-primary"
                      : "rounded-full border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10"
                  }
                >
                  {department.label}
                </button>
              ))}
            </div>
          )}

          <div className="mb-4 flex flex-wrap items-center gap-3">
            <label className="flex items-center gap-2 text-xs font-medium text-primary">
              Status
              <select
                value={status}
                onChange={(event) => {
                  setStatus(event.target.value as ServiceRequestStatus | "");
                  setPage(1);
                }}
                className="rounded-lg border border-asquare-border-strong bg-asquare-panel p-2 text-xs text-primary outline-none focus:border-asquare-primary"
              >
                <option value="">All</option>
                {SERVICE_REQUEST_STATUSES.map((value) => (
                  <option key={value} value={value}>
                    {statusLabel[value]}
                  </option>
                ))}
              </select>
            </label>
            {result && (
              <span className="text-xs text-subtle">
                {result.totalCount} request{result.totalCount === 1 ? "" : "s"}
              </span>
            )}
          </div>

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
            <table className="w-full min-w-[820px]">
              <thead className="table-head">
                <tr>
                  <th className="px-5 py-3">Reference</th>
                  <th>Request</th>
                  <th>Requester</th>
                  <th>Department</th>
                  <th>Status</th>
                  <th>Received</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {loading && !result && (
                  <tr>
                    <td
                      colSpan={7}
                      className="px-5 py-8 text-center text-xs text-subtle"
                    >
                      Loading service requests...
                    </td>
                  </tr>
                )}
                {result && result.items.length === 0 && !loading && (
                  <tr>
                    <td
                      colSpan={7}
                      className="px-5 py-8 text-center text-xs text-subtle"
                    >
                      {status
                        ? "No service requests with that status."
                        : "No service requests have been submitted through the website yet."}
                    </td>
                  </tr>
                )}
                {result?.items.map((item) => (
                  <tr key={item.id} className="border-b border-asquare-border">
                    <td className="px-5 py-4 font-mono text-xs text-muted">
                      {item.referenceCode}
                    </td>
                    <td className="max-w-[260px] truncate font-semibold text-primary">
                      {item.requestTitle}
                    </td>
                    <td className="text-xs text-muted">
                      {item.requesterName}
                      <span className="block text-subtle">
                        {item.organization ? `${item.organization} - ` : ""}
                        {item.email}
                      </span>
                    </td>
                    <td className="text-xs text-muted">
                      {seededDepartmentLabel(item.departmentId)}
                    </td>
                    <td>
                      <Badge tone={statusTone[item.status]} dot>
                        {statusLabel[item.status]}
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
        <ServiceRequestModal
          key={selected.id}
          initial={selected}
          canChangeStatus={canChangeSubmissionStatus(permissions)}
          onClose={() => setSelected(null)}
          onChanged={patchRow}
        />
      )}
    </div>
  );
}
