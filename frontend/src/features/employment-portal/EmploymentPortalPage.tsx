"use client";

import Link from "next/link";
import {
  useCallback,
  useEffect,
  useState,
  type FormEvent,
  type ReactNode,
} from "react";
import {
  FiCheckCircle,
  FiChevronDown,
  FiChevronLeft,
  FiChevronRight,
  FiClock,
  FiInbox,
  FiPlus,
  FiSearch,
  FiUserCheck,
  FiUserX,
  FiUsers,
  FiX,
} from "react-icons/fi";
import { Avatar, Badge, Panel } from "@/shared/components/ui";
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
  primaryButtonClass,
  secondaryButtonClass,
  statusLabel,
  statusTone,
} from "./ui";

const PAGE_SIZE = 25;
const MAX_VISIBLE_ROLES = 3;
const SEARCH_DEBOUNCE_MS = 350;

const DEPARTMENT_DOT_COLORS = [
  "bg-violet-400",
  "bg-sky-400",
  "bg-orange-400",
  "bg-emerald-400",
  "bg-pink-400",
];

function departmentDotColor(code: string | null) {
  if (!code) return "bg-subtle";
  let hash = 0;
  for (let i = 0; i < code.length; i += 1) {
    hash = (hash * 31 + code.charCodeAt(i)) >>> 0;
  }
  return DEPARTMENT_DOT_COLORS[hash % DEPARTMENT_DOT_COLORS.length];
}

type StatsByStatus = Record<EmploymentStatus, number>;

function StatTile({
  label,
  value,
  icon,
  tone,
  active,
  onClick,
}: {
  label: string;
  value: number | null;
  icon: ReactNode;
  tone: "primary" | "teal" | "amber" | "red";
  active: boolean;
  onClick: () => void;
}) {
  const toneClass = {
    primary: "bg-asquare-muted text-asquare-primary",
    teal: "bg-asquare-success/10 text-asquare-success",
    amber: "bg-asquare-warning/15 text-asquare-warning",
    red: "bg-asquare-destructive/10 text-asquare-destructive",
  }[tone];

  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={active}
      className={`flex items-center gap-3 rounded-xl border p-4 text-left shadow-card transition-colors duration-200 ${
        active
          ? "border-asquare-primary bg-asquare-muted/60"
          : "border-asquare-border bg-asquare-panel hover:border-asquare-border-strong"
      }`}
    >
      <span
        aria-hidden
        className={`grid h-10 w-10 shrink-0 place-items-center rounded-lg text-base ${toneClass}`}
      >
        {icon}
      </span>
      <span className="min-w-0">
        <span className="block text-2xl font-semibold tabular-nums text-primary">
          {value === null ? "—" : value}
        </span>
        <span className="block truncate text-xs text-muted">{label}</span>
      </span>
    </button>
  );
}

function FilterSelect({
  icon,
  value,
  onChange,
  children,
  label,
}: {
  icon: ReactNode;
  value: string;
  onChange: (value: string) => void;
  children: ReactNode;
  label: string;
}) {
  return (
    <div className="relative">
      <span className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-muted">
        {icon}
      </span>
      <select
        aria-label={label}
        className="appearance-none rounded-full border border-asquare-border bg-asquare-panel py-2 pl-9 pr-8 text-xs font-semibold text-primary"
        value={value}
        onChange={(e) => onChange(e.target.value)}
      >
        {children}
      </select>
      <FiChevronDown
        aria-hidden
        className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-muted"
      />
    </div>
  );
}

function SkeletonRows({ count }: { count: number }) {
  return (
    <>
      {Array.from({ length: count }).map((_, index) => (
        <tr key={index} className="border-b border-asquare-border">
          <td className="px-5 py-4">
            <div className="flex items-center gap-3">
              <div className="h-10 w-10 shrink-0 animate-pulse rounded-full bg-asquare-muted" />
              <div className="space-y-2">
                <div className="h-3.5 w-32 animate-pulse rounded bg-asquare-muted" />
                <div className="h-3 w-40 animate-pulse rounded bg-asquare-muted" />
              </div>
            </div>
          </td>
          <td>
            <div className="h-3.5 w-24 animate-pulse rounded bg-asquare-muted" />
          </td>
          <td>
            <div className="h-3.5 w-20 animate-pulse rounded bg-asquare-muted" />
          </td>
          <td className="py-2 pr-4">
            <div className="h-5 w-16 animate-pulse rounded-full bg-asquare-muted" />
          </td>
          <td>
            <div className="h-5 w-24 animate-pulse rounded-full bg-asquare-muted" />
          </td>
        </tr>
      ))}
    </>
  );
}

export function EmploymentPortalPage() {
  const [query, setQuery] = useState<EmploymentListQuery>({
    page: 1,
    pageSize: PAGE_SIZE,
  });
  const [searchText, setSearchText] = useState("");
  const [result, setResult] = useState<EmploymentListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [stats, setStats] = useState<StatsByStatus | null>(null);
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

  const loadStats = useCallback(async (signal?: AbortSignal) => {
    try {
      const results = await Promise.all(
        EMPLOYMENT_STATUSES.map((status) =>
          employmentApi.list({ status, pageSize: 1 }, signal),
        ),
      );
      if (signal?.aborted) return;
      setStats(
        Object.fromEntries(
          EMPLOYMENT_STATUSES.map((status, index) => [
            status,
            results[index].totalCount,
          ]),
        ) as StatsByStatus,
      );
    } catch {
      // Non-critical: the table below still loads and shows the real data.
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  useEffect(() => {
    const controller = new AbortController();
    void loadStats(controller.signal);
    return () => controller.abort();
  }, [loadStats]);

  useEffect(() => {
    const next = searchText.trim() || undefined;
    const handle = setTimeout(() => {
      setQuery((current) =>
        current.search === next ? current : { ...current, page: 1, search: next },
      );
    }, SEARCH_DEBOUNCE_MS);
    return () => clearTimeout(handle);
  }, [searchText]);

  function patchQuery(next: Partial<EmploymentListQuery>) {
    setQuery((current) => ({ ...current, page: 1, ...next }));
  }

  function onSearch(event: FormEvent) {
    event.preventDefault();
    patchQuery({ search: searchText.trim() || undefined });
  }

  function toggleStatus(status: EmploymentStatus) {
    patchQuery({ status: query.status === status ? undefined : status });
  }

  function clearFilters() {
    setSearchText("");
    setQuery({ page: 1, pageSize: PAGE_SIZE });
  }

  const hasActiveFilters = Boolean(
    query.status || query.departmentId || query.roleCode || query.search,
  );

  const total = stats
    ? stats.Active + stats.PendingOnboarding + stats.Deactivated
    : null;

  const totalPages = result
    ? Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    : 1;
  const page = query.page ?? 1;
  const from =
    result && result.totalCount > 0 ? (page - 1) * result.pageSize + 1 : 0;
  const to = result ? Math.min(page * result.pageSize, result.totalCount) : 0;

  return (
    <PortalShell
      title="Employment Portal"
      sub="Employees, their roles, and the committee permissions they hold."
      action={
        canManage ? (
          <button
            type="button"
            className={`${primaryButtonClass} inline-flex items-center gap-2`}
            onClick={() => setCreating(true)}
          >
            <FiPlus className="h-4 w-4" aria-hidden />
            New employee
          </button>
        ) : null
      }
    >
      {created ? (
        <Panel
          title={
            <span className="inline-flex items-center gap-2">
              <FiCheckCircle className="h-4 w-4 text-asquare-success" aria-hidden />
              {created.result.employee.displayName} was created
            </span>
          }
          sub={`#${created.result.employee.employeeNumber} · ${created.result.employee.workEmail} · ${statusLabel(created.result.employee.employmentStatus)}`}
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

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        <StatTile
          label="All employees"
          value={total}
          icon={<FiUsers aria-hidden />}
          tone="primary"
          active={!query.status}
          onClick={() => patchQuery({ status: undefined })}
        />
        <StatTile
          label="Active"
          value={stats?.Active ?? null}
          icon={<FiUserCheck aria-hidden />}
          tone="teal"
          active={query.status === "Active"}
          onClick={() => toggleStatus("Active")}
        />
        <StatTile
          label="Pending onboarding"
          value={stats?.PendingOnboarding ?? null}
          icon={<FiClock aria-hidden />}
          tone="amber"
          active={query.status === "PendingOnboarding"}
          onClick={() => toggleStatus("PendingOnboarding")}
        />
        <StatTile
          label="Deactivated"
          value={stats?.Deactivated ?? null}
          icon={<FiUserX aria-hidden />}
          tone="red"
          active={query.status === "Deactivated"}
          onClick={() => toggleStatus("Deactivated")}
        />
      </div>

      <Panel
        title="Employees"
        sub={
          result
            ? `${result.totalCount} employee${result.totalCount === 1 ? "" : "s"} match your filters`
            : undefined
        }
      >
        <div className="flex flex-col gap-3 border-b border-asquare-border px-5 py-4 lg:flex-row lg:items-center lg:justify-between">
          <form className="relative w-full max-w-sm" onSubmit={onSearch}>
            <FiSearch
              aria-hidden
              className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-muted"
            />
            <input
              className="w-full rounded-full border border-asquare-border bg-asquare-panel py-2 pl-9 pr-9 text-sm text-primary"
              value={searchText}
              onChange={(e) => setSearchText(e.target.value)}
              placeholder="Search name, email or number"
              aria-label="Search employees"
            />
            {searchText ? (
              <button
                type="button"
                aria-label="Clear search"
                className="absolute right-2.5 top-1/2 -translate-y-1/2 text-muted hover:text-primary"
                onClick={() => setSearchText("")}
              >
                <FiX />
              </button>
            ) : null}
          </form>

          <div className="flex flex-wrap items-center gap-2">
            <FilterSelect
              label="Filter by department"
              icon={<FiUsers aria-hidden />}
              value={query.departmentId ?? ""}
              onChange={(value) =>
                patchQuery({ departmentId: value || undefined })
              }
            >
              <option value="">All departments</option>
              {DEPARTMENTS.map((department) => (
                <option key={department.id} value={department.id}>
                  {department.displayName}
                </option>
              ))}
            </FilterSelect>
            <FilterSelect
              label="Filter by role"
              icon={<FiUserCheck aria-hidden />}
              value={query.roleCode ?? ""}
              onChange={(value) =>
                patchQuery({ roleCode: (value || undefined) as RoleCode | undefined })
              }
            >
              <option value="">All roles</option>
              {ROLE_CODES.map((role) => (
                <option key={role} value={role}>
                  {role}
                </option>
              ))}
            </FilterSelect>
            {hasActiveFilters ? (
              <button
                type="button"
                className="text-xs font-semibold text-muted hover:text-primary"
                onClick={clearFilters}
              >
                Clear filters
              </button>
            ) : null}
          </div>
        </div>

        {error ? (
          <p
            className="px-5 py-4 text-sm text-asquare-destructive"
            role="alert"
          >
            {error}
          </p>
        ) : null}

        {!error ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[820px]">
              <thead className="border-b border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
                <tr>
                  <th className="px-5 py-3">Employee</th>
                  <th>Job title</th>
                  <th>Department</th>
                  <th>Roles</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {loading ? <SkeletonRows count={6} /> : null}
                {!loading && result?.items.length === 0 ? (
                  <tr>
                    <td colSpan={5} className="px-5 py-16">
                      <div className="flex flex-col items-center gap-3 text-center">
                        <span
                          aria-hidden
                          className="grid h-12 w-12 place-items-center rounded-full bg-asquare-muted text-asquare-primary"
                        >
                          <FiInbox className="h-5 w-5" />
                        </span>
                        <p className="text-sm font-medium text-primary">
                          No employees match these filters
                        </p>
                        <p className="text-xs text-muted">
                          Try a different search term or clear your filters.
                        </p>
                        {hasActiveFilters ? (
                          <button
                            type="button"
                            className={secondaryButtonClass}
                            onClick={clearFilters}
                          >
                            Clear filters
                          </button>
                        ) : null}
                      </div>
                    </td>
                  </tr>
                ) : null}
                {!loading &&
                  result?.items.map((employee) => (
                    <tr
                      className="border-b border-asquare-border transition-colors duration-200 hover:bg-asquare-muted/40"
                      key={employee.id}
                    >
                      <td className="px-5 py-3">
                        <div className="flex items-center gap-3">
                          <Avatar
                            name={employee.displayName}
                            employeeId={employee.id}
                            gender={employee.gender}
                          />
                          <div className="min-w-0">
                            <Link
                              className="font-medium text-primary hover:underline"
                              href={`/employment-portal/${employee.id}`}
                            >
                              {employee.displayName}
                            </Link>
                            <p className="truncate text-xs text-subtle">
                              {employee.workEmail} · #{employee.employeeNumber}
                            </p>
                          </div>
                        </div>
                      </td>
                      <td className="text-sm">
                        {employee.currentJobTitle ?? "—"}
                      </td>
                      <td className="text-sm">
                        <span className="inline-flex items-center">
                          <span
                            aria-hidden
                            className={`mr-2 inline-block h-2 w-2 rounded-full ${departmentDotColor(employee.currentDepartmentCode)}`}
                          />
                          {departmentName(employee.currentDepartmentId, {
                            code: employee.currentDepartmentCode,
                          })}
                        </span>
                      </td>
                      <td className="py-2 pr-4">
                        {employee.activeRoleCodes.length ? (
                          <span className="flex flex-wrap gap-1">
                            {employee.activeRoleCodes
                              .slice(0, MAX_VISIBLE_ROLES)
                              .map((role) => (
                                <Badge key={role}>{role}</Badge>
                              ))}
                            {employee.activeRoleCodes.length >
                            MAX_VISIBLE_ROLES ? (
                              <Badge tone="slate">
                                +
                                {employee.activeRoleCodes.length -
                                  MAX_VISIBLE_ROLES}
                              </Badge>
                            ) : null}
                          </span>
                        ) : (
                          <span className="text-sm text-subtle">—</span>
                        )}
                      </td>
                      <td>
                        <Badge tone={statusTone(employee.employmentStatus)} dot>
                          {statusLabel(employee.employmentStatus)}
                        </Badge>
                      </td>
                    </tr>
                  ))}
              </tbody>
            </table>
          </div>
        ) : null}

        {result && result.totalCount > 0 ? (
          <div className="flex items-center justify-between px-5 py-3 text-xs text-muted">
            <span>
              Showing {from}–{to} of {result.totalCount} employee
              {result.totalCount === 1 ? "" : "s"} · page {page} of{" "}
              {totalPages}
            </span>
            <span className="flex gap-2">
              <button
                type="button"
                className={`${secondaryButtonClass} inline-flex items-center gap-1`}
                disabled={page <= 1 || loading}
                onClick={() =>
                  setQuery((current) => ({ ...current, page: page - 1 }))
                }
              >
                <FiChevronLeft className="h-3.5 w-3.5" aria-hidden />
                Previous
              </button>
              <button
                type="button"
                className={`${secondaryButtonClass} inline-flex items-center gap-1`}
                disabled={page >= totalPages || loading}
                onClick={() =>
                  setQuery((current) => ({ ...current, page: page + 1 }))
                }
              >
                Next
                <FiChevronRight className="h-3.5 w-3.5" aria-hidden />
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
            void loadStats();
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
