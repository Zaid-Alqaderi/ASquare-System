"use client";

import { useCallback, useEffect, useState, type ReactNode } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import {
  employmentApi,
  InternalApiError,
  type EmploymentDetail,
} from "@/shared/lib/api";
import { ResendActivationButton } from "./ActivationEmailNotice";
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
              <th className={index === 0 ? "px-5 py-2" : "py-2"} key={label}>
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

export function EmployeeDetailPage({ employeeId }: { employeeId: string }) {
  const [employee, setEmployee] = useState<EmploymentDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [action, setAction] = useState<EmployeeAction | null>(null);
  const [notice, setNotice] = useState("");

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
    return () => controller.abort();
  }, [load]);

  const activeRoles =
    employee?.roleHistory.filter((role) => !role.endedAt) ?? [];
  const activeCommittees =
    employee?.committeeHistory.filter((membership) => !membership.endedAt) ??
    [];
  const status = employee?.employmentStatus;

  return (
    <PortalShell
      title={employee?.displayName ?? "Employee"}
      sub={
        employee
          ? `${employee.workEmail} · #${employee.employeeNumber}`
          : undefined
      }
      backHref="/employment-portal"
      backLabel="Employment Portal"
      action={
        employee ? (
          <div className="flex flex-wrap items-center gap-2">
            <Badge tone={statusTone(employee.employmentStatus)}>
              {statusLabel(employee.employmentStatus)}
            </Badge>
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
        <>
          <Panel title="Summary">
            <dl className="divide-y divide-asquare-border px-5 pb-3">
              <Row label="Job title">
                {employee.currentJob?.jobTitle ?? "—"}
              </Row>
              <Row label="Department">
                {employee.currentDepartment
                  ? departmentName(employee.currentDepartment.departmentId, {
                      displayName:
                        employee.currentDepartment.departmentDisplayName,
                      code: employee.currentDepartment.departmentCode,
                    })
                  : "None"}
              </Row>
              <Row label="Hired">{formatDateTime(employee.hiredAt)}</Row>
              <Row label="Activated">
                {formatDateTime(employee.activatedAt)}
              </Row>
              <Row label="Deactivated">
                {formatDateTime(employee.deactivatedAt)}
              </Row>
              <Row label="Sign-in credential">
                {employee.hasActiveIdentityCredential
                  ? "Set up"
                  : "Not set up yet"}
              </Row>
            </dl>
            {status === "PendingOnboarding" ? (
              <div className="border-t border-asquare-border px-5 py-4">
                <p className="mb-2 text-xs text-muted">
                  The employee activates their account from the emailed link,
                  after which you can activate them here.
                </p>
                <ResendActivationButton
                  employeeId={employee.id}
                  displayName={employee.displayName}
                />
              </div>
            ) : null}
          </Panel>

          <Panel
            title="Job & department"
            action={
              status === "Active" ? (
                <div className="flex gap-2">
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
            <HistoryTable
              head={["Department", "From", "To", "Reason"]}
              empty="No department history."
              rows={employee.departmentHistory.map((membership) => [
                departmentName(membership.departmentId, {
                  displayName: membership.departmentDisplayName,
                  code: membership.departmentCode,
                }),
                formatDateTime(membership.startedAt),
                membership.endedAt
                  ? formatDateTime(membership.endedAt)
                  : "Current",
                membership.changeReason || "—",
              ])}
            />
          </Panel>

          <Panel
            title="Roles"
            action={
              status === "Active" ? (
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
            <HistoryTable
              head={["Role", "Scope", "From", "To", ""]}
              empty="No roles."
              rows={employee.roleHistory.map((role) => [
                role.roleDisplayName ?? role.roleCode,
                role.scopeDepartmentId
                  ? departmentName(role.scopeDepartmentId)
                  : "—",
                formatDateTime(role.startedAt),
                role.endedAt ? formatDateTime(role.endedAt) : "Current",
                !role.endedAt &&
                status === "Active" &&
                role.roleCode !== "CEO" ? (
                  <button
                    type="button"
                    className="text-xs font-semibold text-asquare-destructive hover:underline"
                    onClick={() =>
                      setAction({ kind: "revokeRole", roleCode: role.roleCode })
                    }
                  >
                    Revoke
                  </button>
                ) : null,
              ])}
            />
            {activeRoles.length === 0 ? null : (
              <p className="px-5 py-3 text-xs text-muted">
                Active: {activeRoles.map((role) => role.roleCode).join(", ")}.
                The CEO role changes only through CEO handover.
              </p>
            )}
          </Panel>

          <Panel
            title="Committees"
            action={
              status === "Active" ? (
                <button
                  type="button"
                  className={secondaryButtonClass}
                  onClick={() => setAction({ kind: "assignCommittee" })}
                >
                  Add membership
                </button>
              ) : undefined
            }
          >
            <HistoryTable
              head={["Committee", "From", "To", ""]}
              empty="No committee memberships."
              rows={employee.committeeHistory.map((membership) => [
                membership.groupDisplayName ??
                  membership.groupCode ??
                  membership.organizationalGroupId,
                formatDateTime(membership.startedAt),
                membership.endedAt
                  ? formatDateTime(membership.endedAt)
                  : "Current",
                !membership.endedAt && status === "Active" ? (
                  <button
                    type="button"
                    className="text-xs font-semibold text-asquare-destructive hover:underline"
                    onClick={() =>
                      setAction({
                        kind: "revokeCommittee",
                        membershipId: membership.id,
                        groupName:
                          membership.groupDisplayName ??
                          membership.groupCode ??
                          "this committee",
                      })
                    }
                  >
                    Revoke
                  </button>
                ) : null,
              ])}
            />
            {activeCommittees.length === 0 ? null : (
              <p className="px-5 py-3 text-xs text-muted">
                {activeCommittees.length} active membership
                {activeCommittees.length === 1 ? "" : "s"}.
              </p>
            )}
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

          {action ? (
            <EmployeeActionDialog
              action={action}
              employee={employee}
              onClose={() => setAction(null)}
              onConflict={() => void load()}
              onSuccess={(updated) => {
                setEmployee(updated);
                setAction(null);
                setNotice("Saved.");
              }}
            />
          ) : null}
        </>
      ) : null}
    </PortalShell>
  );
}
