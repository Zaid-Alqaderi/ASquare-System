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
import { CreateEmployeeDialog } from "./CreateEmployeeDialog";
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
  const [created, setCreated] = useState<EmploymentCreateResult | null>(null);
  const permissions = useEffectivePermissions();
  // Until the answer arrives, keep the CEO action visible; the backend still returns 403 to anyone else.
  const canManage = permissions === null || hasRole(permissions, "CEO");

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
      sub="Hire, activate and manage employees and committees."
      action={
        <div className="flex gap-2">
          <Link
            className={secondaryButtonClass}
            href="/employment-portal/committees"
          >
            Committees
          </Link>
          {canManage ? (
            <button
              type="button"
              className={primaryButtonClass}
              onClick={() => setCreating(true)}
            >
              New employee
            </button>
          ) : null}
        </div>
      }
    >
      {created ? (
        <Panel
          title={`${created.employee.displayName} was created`}
          sub={`${created.employee.workEmail} · ${statusLabel(created.employee.employmentStatus)}`}
          action={
            <div className="flex gap-2">
              <Link
                className={secondaryButtonClass}
                href={`/employment-portal/${created.employee.id}`}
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
          <div className="px-5 pb-5">
            <ActivationEmailNotice
              employeeId={created.employee.id}
              displayName={created.employee.displayName}
              outcome={created.activationEmail}
            />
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
                  <td className="text-sm">
                    {employee.activeRoleCodes.length
                      ? employee.activeRoleCodes.join(", ")
                      : "—"}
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
          onCreated={(next) => {
            setCreating(false);
            setCreated(next);
            void load();
          }}
        />
      ) : null}
    </PortalShell>
  );
}
