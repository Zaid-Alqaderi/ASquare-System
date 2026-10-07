"use client";

import Link from "next/link";
import {
  Suspense,
  useCallback,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import { Badge, Panel } from "@/shared/components/ui";
import {
  committeesApi,
  employmentApi,
  InternalApiError,
  type EmployeeCommitteeAccess,
  type EmployeePermissionBreakdown,
  type EmploymentDetail,
  type PermissionDefinition,
} from "@/shared/lib/api";
import {
  hasRole,
  invalidateEffectivePermissions,
  useEffectivePermissions,
} from "@/shared/hooks/useEffectivePermissions";
import { ResendActivationButton } from "./ActivationEmailNotice";
import { CommitteeMembershipCard } from "./components/CommitteeMembershipCard";
import { EffectivePermissionsList } from "./components/EffectivePermissionsList";
import { IndividualGrantsDialog } from "./components/IndividualGrantsDialog";
import { UrlTabs } from "./components/UrlTabs";
import { departmentName } from "./departments";
import { describeError } from "./errors";
import {
  EmployeeActionDialog,
  type EmployeeAction,
} from "./EmployeeActionDialog";
import { PortalShell } from "./PortalShell";
import {
  dangerButtonClass,
  formatDateTime,
  primaryButtonClass,
  secondaryButtonClass,
  statusLabel,
  statusTone,
} from "./ui";
import {
  buildPermissionSources,
  countSourcedPermissions,
} from "./utils/permission-sources.utils";

const TABS = [
  { id: "overview", label: "Overview" },
  { id: "access", label: "Access" },
  { id: "committees", label: "Committees" },
  { id: "history", label: "History" },
] as const;

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="grid grid-cols-3 gap-2 py-2 text-sm">
      <dt className="text-muted">{label}</dt>
      <dd className="col-span-2">{children}</dd>
    </div>
  );
}

function HistoryTable({
  head,
  rows,
  empty,
}: {
  head: string[];
  rows: ReactNode[][];
  empty: string;
}) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full min-w-[560px] text-sm">
        <thead className="border-y border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
          <tr>
            {head.map((label, index) => (
              <th className={index === 0 ? "px-5 py-2" : "py-2"} key={label || index}>
                {label}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.length === 0 ? (
            <tr>
              <td className="px-5 py-3 text-muted" colSpan={head.length}>
                {empty}
              </td>
            </tr>
          ) : null}
          {rows.map((cells, rowIndex) => (
            <tr className="border-b border-asquare-border" key={rowIndex}>
              {cells.map((cell, index) => (
                <td className={index === 0 ? "px-5 py-3" : "py-3"} key={index}>
                  {cell}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function AccessStat({ label, value, href }: { label: string; value: number; href?: string }) {
  const body = (
    <>
      <p className="text-2xl font-semibold text-primary">{value}</p>
      <p className="text-xs text-muted">{label}</p>
    </>
  );
  return href ? (
    <Link
      href={href}
      className="rounded-xl border border-asquare-border bg-asquare-panel p-4 transition-colors hover:border-asquare-primary"
    >
      {body}
    </Link>
  ) : (
    <div className="rounded-xl border border-asquare-border bg-asquare-panel p-4">{body}</div>
  );
}

export function EmployeeDetailPage({ employeeId }: { employeeId: string }) {
  const [employee, setEmployee] = useState<EmploymentDetail | null>(null);
  const [breakdown, setBreakdown] = useState<EmployeePermissionBreakdown | null>(null);
  const [catalog, setCatalog] = useState<PermissionDefinition[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [accessError, setAccessError] = useState("");
  const [action, setAction] = useState<EmployeeAction | null>(null);
  const [grantsFor, setGrantsFor] = useState<EmployeeCommitteeAccess | null>(null);
  const [notice, setNotice] = useState("");
  const canManage = hasRole(useEffectivePermissions(), "CEO");

  const loadAccess = useCallback(
    async (signal?: AbortSignal) => {
      try {
        const [nextBreakdown, nextCatalog] = await Promise.all([
          employmentApi.permissions(employeeId, signal),
          committeesApi.permissions(signal),
        ]);
        setBreakdown(nextBreakdown);
        setCatalog(nextCatalog);
        setAccessError("");
      } catch (cause) {
        if (!signal?.aborted) {
          setAccessError(describeError(cause, "Could not load the employee's permissions."));
        }
      }
    },
    [employeeId],
  );

  const load = useCallback(
    async (signal?: AbortSignal) => {
      try {
        setEmployee(await employmentApi.get(employeeId, signal));
        setError("");
      } catch (cause) {
        if (signal?.aborted) {
          return;
        }
        setError(
          cause instanceof InternalApiError && cause.status === 404
            ? "That employee does not exist."
            : describeError(cause, "Could not load the employee."),
        );
      } finally {
        if (!signal?.aborted) {
          setLoading(false);
        }
      }
    },
    [employeeId],
  );

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    void load(controller.signal);
    void loadAccess(controller.signal);
    return () => controller.abort();
  }, [load, loadAccess]);

  const reloadAll = useCallback(() => {
    void load();
    void loadAccess();
  }, [load, loadAccess]);

  const permissionGroups = useMemo(
    () => buildPermissionSources(breakdown?.committees ?? [], catalog),
    [breakdown, catalog],
  );

  const activeRoles = employee?.roleHistory.filter((role) => !role.endedAt) ?? [];
  const pastCommittees = employee?.committeeHistory.filter((membership) => membership.endedAt) ?? [];
  const status = employee?.employmentStatus;
  const canManageActive = canManage && status === "Active";
  const tabHref = (tab: string) => `/employment-portal/${employeeId}?tab=${tab}`;

  const overview = employee ? (
    <>
      <Panel title="Summary">
        <dl className="divide-y divide-asquare-border px-5 pb-3">
          <Row label="Job title">{employee.currentJob?.jobTitle ?? "—"}</Row>
          <Row label="Department">
            {employee.currentDepartment
              ? departmentName(employee.currentDepartment.departmentId, {
                  displayName: employee.currentDepartment.departmentDisplayName,
                  code: employee.currentDepartment.departmentCode,
                })
              : "None"}
          </Row>
          <Row label="Hired">{formatDateTime(employee.hiredAt)}</Row>
          <Row label="Activated">{formatDateTime(employee.activatedAt)}</Row>
          <Row label="Deactivated">{formatDateTime(employee.deactivatedAt)}</Row>
          <Row label="Sign-in credential">
            {employee.hasActiveIdentityCredential ? "Set up" : "Not set up yet"}
          </Row>
        </dl>
        {status === "PendingOnboarding" && canManage ? (
          <div className="border-t border-asquare-border px-5 py-4">
            <p className="mb-2 text-xs text-muted">
              The employee activates their account from the emailed link, after which you can activate them here.
            </p>
            <ResendActivationButton employeeId={employee.id} displayName={employee.displayName} />
          </div>
        ) : null}
      </Panel>

      <Panel
        title="Job & department"
        sub="Full history is on the History tab."
        action={
          canManageActive ? (
            <div className="flex flex-wrap gap-2">
              <button
                type="button"
                className={secondaryButtonClass}
                onClick={() => setAction({ kind: "promote" })}
              >
                Change job title
              </button>
              <button
                type="button"
                className={secondaryButtonClass}
                onClick={() => setAction({ kind: "transfer" })}
              >
                Transfer
              </button>
              {employee.currentDepartment ? (
                <button
                  type="button"
                  className={secondaryButtonClass}
                  onClick={() => setAction({ kind: "revokeDepartment" })}
                >
                  Revoke department
                </button>
              ) : null}
            </div>
          ) : undefined
        }
      >
        <dl className="divide-y divide-asquare-border px-5 pb-3">
          <Row label="Current job">
            {employee.currentJob
              ? `${employee.currentJob.jobTitle} · since ${formatDateTime(employee.currentJob.startedAt)}`
              : "—"}
          </Row>
          <Row label="Current department">
            {employee.currentDepartment
              ? `${departmentName(employee.currentDepartment.departmentId, {
                  displayName: employee.currentDepartment.departmentDisplayName,
                  code: employee.currentDepartment.departmentCode,
                })} · since ${formatDateTime(employee.currentDepartment.startedAt)}`
              : "None"}
          </Row>
        </dl>
      </Panel>

      <Panel
        title="Strikes"
        sub="Disciplinary strikes recorded against this employee."
        action={
          canManage ? (
            <button
              type="button"
              className={dangerButtonClass}
              onClick={() => setAction({ kind: "addStrike" })}
            >
              Add strike
            </button>
          ) : undefined
        }
      >
        <div className="px-5 pb-5">
          {employee.strikes.length === 0 ? (
            <p className="text-sm text-muted">No strikes recorded.</p>
          ) : (
            <ul className="divide-y divide-asquare-border rounded-lg border border-asquare-border">
              {employee.strikes.map((strike) => (
                <li
                  key={strike.id}
                  className="flex items-start justify-between gap-2 px-3 py-2.5 text-sm"
                >
                  <div>
                    <p>{strike.reason}</p>
                    <p className="mt-1 text-[11px] text-subtle">
                      {formatDateTime(strike.issuedAt)}
                    </p>
                  </div>
                  {canManage ? (
                    <button
                      type="button"
                      className="shrink-0 text-xs font-semibold text-asquare-destructive hover:underline"
                      onClick={() =>
                        setAction({ kind: "removeStrike", strikeId: strike.id })
                      }
                    >
                      Remove
                    </button>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
        </div>
      </Panel>
    </>
  ) : null;

  const access = employee ? (
    <>
      <div className="grid gap-3 sm:grid-cols-3">
        <AccessStat label="Active roles" value={activeRoles.length} />
        <AccessStat
          label="Committee memberships"
          value={breakdown?.committees.length ?? 0}
          href={tabHref("committees")}
        />
        <AccessStat label="Effective permissions" value={countSourcedPermissions(permissionGroups)} />
      </div>

      <Panel
        title="Roles"
        sub="Organizational authority (CEO, Administration, Head of Department, Employee). Roles are not grantable permissions."
        action={
          canManageActive ? (
            <button
              type="button"
              className={secondaryButtonClass}
              onClick={() => setAction({ kind: "assignRole" })}
            >
              Assign role
            </button>
          ) : undefined
        }
      >
        <div className="px-5 pb-5">
          {activeRoles.length === 0 ? (
            <p className="text-sm text-muted">No active roles.</p>
          ) : (
            <ul className="divide-y divide-asquare-border rounded-lg border border-asquare-border">
              {activeRoles.map((role) => (
                <li key={role.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2.5">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone="slate">{role.roleDisplayName ?? role.roleCode}</Badge>
                    {role.scopeDepartmentId ? (
                      <span className="text-xs text-muted">
                        scoped to {departmentName(role.scopeDepartmentId)}
                      </span>
                    ) : null}
                    <span className="text-[11px] text-subtle">since {formatDateTime(role.startedAt)}</span>
                  </div>
                  {canManageActive && role.roleCode !== "CEO" ? (
                    <button
                      type="button"
                      className="text-xs font-semibold text-asquare-destructive hover:underline"
                      onClick={() => setAction({ kind: "revokeRole", roleCode: role.roleCode })}
                    >
                      Revoke
                    </button>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
          <p className="mt-2 text-[11px] text-subtle">The CEO role changes only through CEO handover.</p>
        </div>
      </Panel>

      <Panel
        title="Effective permissions"
        sub="Everything this employee can do beyond their roles, and where each permission comes from."
        action={
          <Link className={secondaryButtonClass} href={tabHref("committees")}>
            {canManage ? "Manage committees" : "View committees"}
          </Link>
        }
      >
        <div className="px-5 pb-5">
          {accessError ? (
            <p className="text-sm text-asquare-destructive" role="alert">
              {accessError}
            </p>
          ) : breakdown ? (
            <EffectivePermissionsList groups={permissionGroups} />
          ) : (
            <p className="text-sm text-muted">Loading permissions…</p>
          )}
        </div>
      </Panel>
    </>
  ) : null;

  const committees = employee ? (
    <>
      <Panel
        title="Committee memberships"
        sub="Members inherit the committee's permissions. Individual grants add access for this employee only."
        action={
          canManageActive ? (
            <button
              type="button"
              className={primaryButtonClass}
              onClick={() => setAction({ kind: "assignCommittee" })}
            >
              Add to committee
            </button>
          ) : undefined
        }
      >
        <div className="grid gap-3 px-5 pb-5">
          {accessError ? (
            <p className="text-sm text-asquare-destructive" role="alert">
              {accessError}
            </p>
          ) : null}
          {!breakdown && !accessError ? (
            <p className="text-sm text-muted">Loading committees…</p>
          ) : null}
          {breakdown?.committees.length === 0 ? (
            <p className="text-sm text-muted">
              Not a member of any committee{canManageActive ? ". Use Add to committee to grant access." : "."}
            </p>
          ) : null}
          {breakdown?.committees.map((membership) => (
            <CommitteeMembershipCard
              key={membership.membershipId}
              access={membership}
              catalog={catalog}
              canManage={canManageActive}
              onEditGrants={() => setGrantsFor(membership)}
              onRemove={() =>
                setAction({
                  kind: "revokeCommittee",
                  membershipId: membership.membershipId,
                  groupName: membership.displayName,
                })
              }
            />
          ))}
        </div>
      </Panel>

      {pastCommittees.length > 0 ? (
        <details className="rounded-xl border border-asquare-border bg-asquare-panel">
          <summary className="cursor-pointer px-5 py-3 text-sm font-semibold text-primary">
            Past memberships ({pastCommittees.length})
          </summary>
          <HistoryTable
            head={["Committee", "From", "To", "Reason"]}
            empty="No past memberships."
            rows={pastCommittees.map((membership) => [
              membership.groupDisplayName ?? membership.groupCode ?? membership.organizationalGroupId,
              formatDateTime(membership.startedAt),
              formatDateTime(membership.endedAt),
              membership.reason || "—",
            ])}
          />
        </details>
      ) : null}
    </>
  ) : null;

  const history = employee ? (
    <>
      <Panel title="Job history">
        <HistoryTable
          head={["Job title", "From", "To", "Reason"]}
          empty="No job history."
          rows={employee.jobHistory.map((job) => [
            job.jobTitle,
            formatDateTime(job.startedAt),
            job.endedAt ? formatDateTime(job.endedAt) : "Current",
            job.changeReason || "—",
          ])}
        />
      </Panel>
      <Panel title="Department history">
        <HistoryTable
          head={["Department", "From", "To", "Reason"]}
          empty="No department history."
          rows={employee.departmentHistory.map((membership) => [
            departmentName(membership.departmentId, {
              displayName: membership.departmentDisplayName,
              code: membership.departmentCode,
            }),
            formatDateTime(membership.startedAt),
            membership.endedAt ? formatDateTime(membership.endedAt) : "Current",
            membership.changeReason || "—",
          ])}
        />
      </Panel>
      <Panel title="Role history">
        <HistoryTable
          head={["Role", "Scope", "From", "To", "Reason"]}
          empty="No roles."
          rows={employee.roleHistory.map((role) => [
            role.roleDisplayName ?? role.roleCode,
            role.scopeDepartmentId ? departmentName(role.scopeDepartmentId) : "—",
            formatDateTime(role.startedAt),
            role.endedAt ? formatDateTime(role.endedAt) : "Current",
            role.reason || "—",
          ])}
        />
      </Panel>
      <Panel title="Committee history">
        <HistoryTable
          head={["Committee", "From", "To", "Reason"]}
          empty="No committee memberships."
          rows={employee.committeeHistory.map((membership) => [
            <Link
              key={membership.id}
              className="hover:underline"
              href={`/employment-portal/committees/${membership.organizationalGroupId}`}
            >
              {membership.groupDisplayName ?? membership.groupCode ?? membership.organizationalGroupId}
            </Link>,
            formatDateTime(membership.startedAt),
            membership.endedAt ? formatDateTime(membership.endedAt) : "Current",
            membership.reason || "—",
          ])}
        />
      </Panel>
      <Panel title="Status history">
        <HistoryTable
          head={["Change", "When", "Reason"]}
          empty="No status changes."
          rows={employee.statusHistory.map((entry) => [
            `${statusLabel(entry.previousStatus)} → ${statusLabel(entry.newStatus)}`,
            formatDateTime(entry.changedAt),
            entry.reason || "—",
          ])}
        />
      </Panel>
      <Panel title="Audit trail">
        <HistoryTable
          head={["Operation", "When", "Reason"]}
          empty="No recorded changes."
          rows={employee.changeSets.map((change) => [
            change.operationType,
            formatDateTime(change.performedAt),
            change.reason || "—",
          ])}
        />
      </Panel>
    </>
  ) : null;

  return (
    <PortalShell
      title={employee?.displayName ?? "Employee"}
      sub={employee ? `${employee.workEmail} · #${employee.employeeNumber}` : undefined}
      backHref="/employment-portal"
      backLabel="All employees"
      action={
        employee ? (
          <div className="flex flex-wrap items-center gap-2">
            <Badge tone={statusTone(employee.employmentStatus)} dot>
              {statusLabel(employee.employmentStatus)}
            </Badge>
            {canManage ? (
              <>
                <button
                  type="button"
                  className={secondaryButtonClass}
                  onClick={() => setAction({ kind: "edit" })}
                >
                  Edit
                </button>
                {status === "PendingOnboarding" ? (
                  <button
                    type="button"
                    className={primaryButtonClass}
                    onClick={() => setAction({ kind: "activate" })}
                  >
                    Activate
                  </button>
                ) : null}
                {status === "Deactivated" ? (
                  <button
                    type="button"
                    className={primaryButtonClass}
                    onClick={() => setAction({ kind: "reactivate" })}
                  >
                    Reactivate
                  </button>
                ) : null}
                {status !== "Deactivated" ? (
                  <button
                    type="button"
                    className={dangerButtonClass}
                    onClick={() => setAction({ kind: "deactivate" })}
                  >
                    Deactivate
                  </button>
                ) : null}
              </>
            ) : (
              <Badge tone="slate">Read-only</Badge>
            )}
          </div>
        ) : null
      }
    >
      {loading ? <p className="text-sm text-muted">Loading employee…</p> : null}
      {error ? (
        <p className="text-sm text-asquare-destructive" role="alert">
          {error}
        </p>
      ) : null}
      {notice ? (
        <p className="text-sm text-asquare-success" role="status">
          {notice}
        </p>
      ) : null}

      {employee ? (
        <Suspense fallback={null}>
          <UrlTabs
            label="Employee sections"
            tabs={TABS}
            panels={{ overview, access, committees, history }}
          />
        </Suspense>
      ) : null}

      {employee && action ? (
        <EmployeeActionDialog
          action={action}
          employee={employee}
          onClose={() => setAction(null)}
          onConflict={reloadAll}
          onSuccess={(updated) => {
            setEmployee(updated);
            setAction(null);
            setNotice("Saved.");
            invalidateEffectivePermissions();
            void loadAccess();
          }}
        />
      ) : null}

      {employee && grantsFor ? (
        <IndividualGrantsDialog
          employeeName={employee.displayName}
          access={grantsFor}
          catalog={catalog}
          onClose={() => setGrantsFor(null)}
          onConflict={() => void loadAccess()}
          onSaved={() => {
            setGrantsFor(null);
            setNotice("Individual grants saved.");
            invalidateEffectivePermissions();
            reloadAll();
          }}
        />
      ) : null}
    </PortalShell>
  );
}
