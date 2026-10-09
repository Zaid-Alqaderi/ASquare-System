"use client";

import { useCallback, useEffect, useState } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import {
  api,
  CAREER_APPLICATION_STATUSES,
  describeApiError,
} from "@/shared/lib/api";
import type {
  CareerApplicationDetail,
  CareerApplicationListItem,
  CareerApplicationListResult,
  CareerApplicationStatus,
  CareerManagementCapabilities,
  CareerOpportunityDetail,
  PublicCareerOpportunityPage,
} from "@/shared/lib/api";
import { Notice } from "@/shared/components/data-panels/Notice";
import { formatInstant } from "@/shared/components/data-panels/format";
import { SEEDED_DEPARTMENTS } from "@/shared/components/data-panels/departments";
import { CareerApplicationModal } from "./CareerApplicationModal";
import { CareerOpportunityDetailModal } from "./CareerOpportunityDetailModal";
import { CareerOpportunityFormDialog } from "./CareerOpportunityFormDialog";
import { statusLabel, statusTone } from "./career-applications.utils";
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

const engagementLabel: Record<string, string> = {
  internship: "Internship",
  "full-time": "Full-time",
  "part-time": "Part-time",
  contract: "Contract",
};

/** Public career opportunities plus internal review of their applications. */
export default function Careers() {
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
  const [capabilities, setCapabilities] =
    useState<CareerManagementCapabilities | null>(null);
  const [opportunities, setOpportunities] =
    useState<PublicCareerOpportunityPage | null>(null);
  const [opportunitiesLoading, setOpportunitiesLoading] = useState(true);
  const [opportunitiesError, setOpportunitiesError] = useState<string | null>(
    null,
  );
  const [publishedNotice, setPublishedNotice] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const [openingOpportunity, setOpeningOpportunity] = useState<string | null>(
    null,
  );
  const [selectedOpportunity, setSelectedOpportunity] =
    useState<CareerOpportunityDetail | null>(null);
  const [opportunityError, setOpportunityError] = useState<string | null>(
    null,
  );

  const [status, setStatus] = useState<CareerApplicationStatus | "">("");
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<CareerApplicationListResult | null>(
    null,
  );
  const [loading, setLoading] = useState(true);
  const [applicationError, setApplicationError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [opening, setOpening] = useState<string | null>(null);
  const [selected, setSelected] = useState<CareerApplicationDetail | null>(
    null,
  );

  useEffect(() => {
    const controller = new AbortController();
    api.careers
      .capabilities(controller.signal)
      .then(setCapabilities)
      .catch((caught) => {
        if (!isAbort(caught)) setCapabilities(null);
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    setOpportunitiesLoading(true);
    api.careers
      .listPublished(controller.signal)
      .then((data) => {
        setOpportunities(data);
        setOpportunitiesError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught)) {
          setOpportunitiesError(
            describeApiError(
              caught,
              "Published career opportunities could not be loaded.",
            ),
          );
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setOpportunitiesLoading(false);
      });
    return () => controller.abort();
  }, [reloadKey]);

  useEffect(() => {
    if (!canView) return;
    const controller = new AbortController();
    setLoading(true);
    api.submissions.careerApplications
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
        setApplicationError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught)) {
          setApplicationError(
            describeApiError(
              caught,
              "Career applications could not be loaded.",
            ),
          );
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [canView, page, status, departmentId, reloadKey]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  const openOpportunity = async (opportunityId: string) => {
    setOpeningOpportunity(opportunityId);
    setOpportunityError(null);
    try {
      const detail = await api.careers.byId(opportunityId);
      if (detail) setSelectedOpportunity(detail);
      else {
        setOpportunityError(
          "This opportunity no longer exists or is not visible to you.",
        );
        reload();
      }
    } catch (caught) {
      setOpportunityError(
        describeApiError(caught, "The opportunity could not be opened."),
      );
    } finally {
      setOpeningOpportunity(null);
    }
  };

  const open = async (item: CareerApplicationListItem) => {
    setOpening(item.id);
    setApplicationError(null);
    try {
      const detail = await api.submissions.careerApplications.byId(item.id);
      if (detail) setSelected(detail);
      else {
        setApplicationError(
          "This application no longer exists or is not visible to you.",
        );
        reload();
      }
    } catch (caught) {
      setApplicationError(
        describeApiError(caught, "The application could not be opened."),
      );
    } finally {
      setOpening(null);
    }
  };

  const patchRow = useCallback((detail: CareerApplicationDetail) => {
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

  return (
    <div className="space-y-6">
      <Panel
        title="Career Opportunities"
        sub="Open opportunities published on the A Square public website."
        action={
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={reload}
              className="text-xs font-semibold text-asquare-accent hover:underline"
            >
              Refresh
            </button>
            {capabilities?.canCreate && (
              <button
                type="button"
                onClick={() => {
                  setPublishedNotice(null);
                  setCreating(true);
                }}
                className="rounded-lg bg-asquare-primary px-3 py-1.5 text-xs font-semibold text-on-primary hover:bg-asquare-primary-600"
              >
                Add career opportunity
              </button>
            )}
          </div>
        }
      >
        <div className="p-6">
          {publishedNotice && (
            <div className="mb-3">
              <Notice tone="info">{publishedNotice}</Notice>
            </div>
          )}
          {opportunitiesError && (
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
                {opportunitiesError}
              </Notice>
            </div>
          )}

          <div className="overflow-x-auto">
            <table className="w-full min-w-[760px]">
              <thead className="table-head">
                <tr>
                  <th className="px-5 py-3">Opportunity</th>
                  <th>Department</th>
                  <th>Type</th>
                  <th>Deadline</th>
                  <th>Public URL</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {opportunitiesLoading && !opportunities && (
                  <tr>
                    <td
                      colSpan={6}
                      className="px-5 py-8 text-center text-xs text-subtle"
                    >
                      Loading published opportunities...
                    </td>
                  </tr>
                )}
                {opportunities &&
                  opportunities.items.length === 0 &&
                  !opportunitiesLoading && (
                    <tr>
                      <td
                        colSpan={6}
                        className="px-5 py-8 text-center text-xs text-subtle"
                      >
                        No career opportunities are currently published.
                      </td>
                    </tr>
                  )}
                {opportunities?.items.map((item) => (
                  <tr key={item.id} className="border-b border-asquare-border">
                    <td className="max-w-[320px] px-5 py-4">
                      <span className="block font-semibold text-primary">
                        {item.title}
                      </span>
                      <span className="mt-0.5 block truncate text-xs text-subtle">
                        {item.summary}
                      </span>
                    </td>
                    <td className="text-xs text-muted">{item.departmentName}</td>
                    <td>
                      <Badge tone="violet">
                        {engagementLabel[item.engagementType]}
                      </Badge>
                    </td>
                    <td className="text-xs text-muted">
                      {item.deadline ? formatInstant(item.deadline) : "No deadline"}
                    </td>
                    <td className="font-mono text-xs text-muted">
                      /careers/{item.slug}/apply
                    </td>
                    <td className="pr-5 text-right">
                      <button
                        type="button"
                        disabled={openingOpportunity !== null}
                        onClick={() => void openOpportunity(item.id)}
                        className="rounded border border-asquare-input px-3 py-1.5 text-xs font-semibold text-primary hover:bg-asquare-primary/10 disabled:opacity-50"
                      >
                        {openingOpportunity === item.id ? "Opening..." : "Open"}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {opportunityError && (
            <div className="mt-3">
              <Notice tone="error">{opportunityError}</Notice>
            </div>
          )}
        </div>
      </Panel>

      {canView && (
        <Panel
          title="Career Applications"
          sub="Applications submitted through the public website. Open one to read it, download the CV and update its status."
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
                    setStatus(event.target.value as CareerApplicationStatus | "");
                    setPage(1);
                  }}
                  className="rounded-lg border border-asquare-border-strong bg-asquare-panel p-2 text-xs text-primary outline-none focus:border-asquare-primary"
                >
                  <option value="">All</option>
                  {CAREER_APPLICATION_STATUSES.map((value) => (
                    <option key={value} value={value}>
                      {statusLabel[value]}
                    </option>
                  ))}
                </select>
              </label>
              {result && (
                <span className="text-xs text-subtle">
                  {result.totalCount} application
                  {result.totalCount === 1 ? "" : "s"}
                </span>
              )}
            </div>

            {applicationError && (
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
                  {applicationError}
                </Notice>
              </div>
            )}

            <div className="overflow-x-auto">
              <table className="w-full min-w-[820px]">
                <thead className="table-head">
                  <tr>
                    <th className="px-5 py-3">Reference</th>
                    <th>Applicant</th>
                    <th>Email</th>
                    <th>Opportunity</th>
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
                        Loading career applications...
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
                          ? "No career applications with that status."
                          : "No career applications have been submitted through the website yet."}
                      </td>
                    </tr>
                  )}
                  {result?.items.map((item) => (
                    <tr key={item.id} className="border-b border-asquare-border">
                      <td className="px-5 py-4 font-mono text-xs text-muted">
                        {item.referenceCode}
                      </td>
                      <td className="max-w-[260px] truncate font-semibold text-primary">
                        {item.applicantName}
                      </td>
                      <td className="text-xs text-muted">{item.email}</td>
                      <td className="max-w-[220px] truncate text-xs text-muted">
                        {item.opportunityTitle ?? "-"}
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
      )}

      {selected && (
        <CareerApplicationModal
          key={selected.id}
          initial={selected}
          canChangeStatus={canChangeSubmissionStatus(permissions)}
          onClose={() => setSelected(null)}
          onChanged={patchRow}
        />
      )}

      {creating && capabilities && (
        <CareerOpportunityFormDialog
          mode="create"
          capabilities={capabilities}
          onClose={() => setCreating(false)}
          onPublished={(opportunity) => {
            setCreating(false);
            setPublishedNotice(
              `${opportunity.title} is now published on the public careers page.`,
            );
            reload();
          }}
        />
      )}

      {selectedOpportunity && (
        <CareerOpportunityDetailModal
          key={selectedOpportunity.id}
          initial={selectedOpportunity}
          onClose={() => setSelectedOpportunity(null)}
          onChanged={(updated) => {
            setSelectedOpportunity(updated);
            reload();
          }}
          onDeleted={(opportunityId) => {
            setSelectedOpportunity(null);
            setPublishedNotice("The career opportunity was deleted.");
            setOpportunities((current) =>
              current
                ? {
                    ...current,
                    items: current.items.filter(
                      (item) => item.id !== opportunityId,
                    ),
                    totalCount: Math.max(0, current.totalCount - 1),
                  }
                : current,
            );
            reload();
          }}
        />
      )}
    </div>
  );
}
