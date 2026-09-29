"use client";

import Link from "next/link";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import {
  employmentApi,
  EMPLOYMENT_STATUSES,
  ROLE_CODES,
  type EmploymentCreateResult,
  type EmploymentListQuery,
  type EmploymentListResult,
  type EmploymentStatus,
  type RoleCode,
} from "@/shared/lib/api";
import {
  hasRole,
  useEffectivePermissions,
} from "@/shared/hooks/useEffectivePermissions";
import { ActivationEmailNotice } from "./ActivationEmailNotice";
import {
  CreateEmployeeDialog,
  type CommitteeSetupResult,
} from "./CreateEmployeeDialog";
import { DEPARTMENTS, departmentName } from "./departments";
import { describeError } from "./errors";
import { PortalShell } from "./PortalShell";
import {
  Field,
  inputClass,
  primaryButtonClass,
  secondaryButtonClass,
  statusLabel,
  statusTone,
} from "./ui";

const PAGE_SIZE = 25;

export function EmploymentPortalPage() {
  const [query, setQuery] = useState<EmploymentListQuery>({
    page: 1,
    pageSize: PAGE_SIZE,
  });
  const [searchText, setSearchText] = useState("");
  const [result, setResult] = useState<EmploymentListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [creating, setCreating] = useState(false);
  const [created, setCreated] = useState<{
    result: EmploymentCreateResult;
    committees: CommitteeSetupResult[];
  } | null>(null);
  const canManage = hasRole(useEffectivePermissions(), "CEO");

  const load = useCallback(
    async (signal?: AbortSignal) => {
      setLoading(true);
      setError("");
      try {
        setResult(await employmentApi.list(query, signal));
      } catch (cause) {
        if (!signal?.aborted) {
          setError(describeError(cause, "Could not load employees."));
        }
      } finally {
        if (!signal?.aborted) {
          setLoading(false);
        }
      }
    },
    [query],
  );

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  function patchQuery(next: Partial<EmploymentListQuery>) {
    setQuery((current) => ({ ...current, page: 1, ...next }));
  }

  function onSearch(event: FormEvent) {
    event.preventDefault();
    patchQuery({ search: searchText.trim() || undefined });
  }

  const totalPages = result
    ? Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    : 1;
  const page = query.page ?? 1;

  return (
    <PortalShell
      title="Employment Portal"
      sub="Employees, their roles, and the committee permissions they hold."
      action={
        canManage ? (
          <button
            type="button"
            className={primaryButtonClass}
            onClick={() => setCreating(true)}
          >
            New employee
          </button>
        ) : null
      }
    >
      {created ? (
        <Panel
          title={`${created.result.employee.displayName} was created`}
          sub={`${created.result.employee.workEmail} · ${statusLabel(created.result.employee.employmentStatus)}`}
          action={
            <div className="flex gap-2">
              <Link
                className={secondaryButtonClass}
                href={`/employment-portal/${created.result.employee.id}`}
              >
                Open
              </Link>
              <button
                type="button"
                className={secondaryButtonClass}
                onClick={() => setCreated(null)}
              >
                Dismiss
              </button>
            </div>
          }
        >
          <div className="grid gap-4 px-5 pb-5">
            <ActivationEmailNotice
              employeeId={created.result.employee.id}
              displayName={created.result.employee.displayName}
              outcome={created.result.activationEmail}
            />
            {created.committees.length > 0 ? (
              <CommitteeSetupSummary
                employeeId={created.result.employee.id}
                results={created.committees}
              />
            ) : null}
          </div>
        </Panel>
      ) : null}

      <Panel title="Employees">
        <form
          className="grid gap-4 px-5 pb-4 md:grid-cols-2 xl:grid-cols-4"
          onSubmit={onSearch}
        >
          <Field label="Search">
            <input
              className={inputClass}
              value={searchText}
              onChange={(e) => setSearchText(e.target.value)}
              placeholder="Name, email or number"
            />
          </Field>
          <Field label="Status">
            <select
              className={inputClass}
              value={query.status ?? ""}
              onChange={(e) =>
                patchQuery({
                  status: (e.target.value || undefined) as
                    EmploymentStatus | undefined,
                })
              }
            >
              <option value="">All</option>
              {EMPLOYMENT_STATUSES.map((status) => (
                <option key={status} value={status}>
                  {statusLabel(status)}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Department">
            <select
              className={inputClass}
              value={query.departmentId ?? ""}
              onChange={(e) =>
                patchQuery({ departmentId: e.target.value || undefined })
              }
            >
              <option value="">All</option>
              {DEPARTMENTS.map((department) => (
                <option key={department.id} value={department.id}>
                  {department.displayName}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Role">
            <select
              className={inputClass}
              value={query.roleCode ?? ""}
              onChange={(e) =>
                patchQuery({
                  roleCode: (e.target.value || undefined) as
                    RoleCode | undefined,
                })
              }
            >
              <option value="">All</option>
              {ROLE_CODES.map((role) => (
                <option key={role} value={role}>
                  {role}
                </option>
              ))}
            </select>
          </Field>
          <div className="md:col-span-2 xl:col-span-4">
            <button type="submit" className={secondaryButtonClass}>
              Search
            </button>
          </div>
        </form>

        {error ? (
          <p
            className="px-5 pb-4 text-sm text-asquare-destructive"
            role="alert"
          >
            {error}
          </p>
        ) : null}

        <div className="overflow-x-auto">
          <table className="w-full min-w-[820px]">
            <thead className="border-y border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
              <tr>
                <th className="px-5 py-3">Employee</th>
                <th>Job title</th>
                <th>Department</th>
                <th>Roles</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr>
                  <td className="px-5 py-4 text-sm text-muted" colSpan={5}>
                    Loading employees…
                  </td>
                </tr>
              ) : null}
              {!loading && !error && result?.items.length === 0 ? (
                <tr>
                  <td className="px-5 py-4 text-sm text-muted" colSpan={5}>
                    No employees match.
                  </td>
                </tr>
              ) : null}
              {result?.items.map((employee) => (
                <tr
                  className="border-b border-asquare-border"
                  key={employee.id}
                >
                  <td className="px-5 py-4">
                    <Link
                      className="font-medium hover:underline"
                      href={`/employment-portal/${employee.id}`}
                    >
                      {employee.displayName}
                    </Link>
                    <p className="text-xs text-subtle">
                      {employee.workEmail} · #{employee.employeeNumber}
                    </p>
                  </td>
                  <td className="text-sm">{employee.currentJobTitle ?? "—"}</td>
                  <td className="text-sm">
                    {departmentName(employee.currentDepartmentId, {
                      code: employee.currentDepartmentCode,
                    })}
                  </td>
                  <td className="py-2 pr-4">
                    {employee.activeRoleCodes.length ? (
                      <span className="flex flex-wrap gap-1">
                        {employee.activeRoleCodes.map((role) => (
                          <Badge key={role}>{role}</Badge>
                        ))}
                      </span>
                    ) : (
                      <span className="text-sm text-subtle">—</span>
                    )}
                  </td>
                  <td>
                    <Badge tone={statusTone(employee.employmentStatus)}>
                      {statusLabel(employee.employmentStatus)}
                    </Badge>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        {result && result.totalCount > 0 ? (
          <div className="flex items-center justify-between px-5 py-3 text-xs text-muted">
            <span>
              {result.totalCount} employee{result.totalCount === 1 ? "" : "s"} ·
              page {page} of {totalPages}
            </span>
            <span className="flex gap-2">
              <button
                type="button"
                className={secondaryButtonClass}
                disabled={page <= 1 || loading}
                onClick={() =>
                  setQuery((current) => ({ ...current, page: page - 1 }))
                }
              >
                Previous
              </button>
              <button
                type="button"
                className={secondaryButtonClass}
                disabled={page >= totalPages || loading}
                onClick={() =>
                  setQuery((current) => ({ ...current, page: page + 1 }))
                }
              >
                Next
              </button>
            </span>
          </div>
        ) : null}
      </Panel>

      {creating ? (
        <CreateEmployeeDialog
          onClose={() => setCreating(false)}
          onCreated={(result, committees) => {
            setCreating(false);
            setCreated({ result, committees });
            void load();
          }}
        />
      ) : null}
    </PortalShell>
  );
}

function CommitteeSetupSummary({
  employeeId,
  results,
}: {
  employeeId: string;
  results: CommitteeSetupResult[];
}) {
  const failures = results.filter((result) => result.status !== "added");
  return (
    <div className="grid gap-2">
      <p className="text-xs font-semibold text-muted">Committees</p>
      <ul className="grid gap-1">
        {results.map((result) => (
          <li key={result.committeeId} className="flex flex-wrap items-center gap-2 text-sm">
            <Badge
              tone={result.status === "added" ? "green" : result.status === "grantsFailed" ? "amber" : "red"}
              dot
            >
              {result.status === "added"
                ? "Added"
                : result.status === "grantsFailed"
                  ? "Added, grants not saved"
                  : "Not added"}
            </Badge>
            <span className="text-primary">{result.committeeName}</span>
            {result.detail ? <span className="text-xs text-muted">{result.detail}</span> : null}
          </li>
        ))}
      </ul>
      {failures.length > 0 ? (
        <Link
          className="text-xs font-semibold text-asquare-primary hover:underline"
          href={`/employment-portal/${employeeId}?tab=committees`}
        >
          Fix on employee page
        </Link>
      ) : null}
    </div>
  );
}
