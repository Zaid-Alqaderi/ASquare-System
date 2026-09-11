"use client";

import { FormEvent, useCallback, useEffect, useState } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import {
  ACTIVATION_RESEND_MS,
  createEmployee,
  InternalApiError,
  listEmployees,
  sendActivation,
  type EmployeeDirectoryItem,
  type EmployeeStatus,
} from "@/shared/lib/api";
import { PageIcon } from "@/features/dashboard/components/PageIcon";
import {
  departmentIconKey,
  departmentLabel,
  KNOWN_DEPARTMENTS,
} from "./departments";
import { createEmployeeSchema } from "./validation";

function formatCountdown(ms: number) {
  const totalSeconds = Math.max(0, Math.ceil(ms / 1000));
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${minutes}:${seconds.toString().padStart(2, "0")}`;
}

function remainingCooldown(sentAt: string | null, now: number) {
  if (!sentAt) {
    return 0;
  }

  const sentMs = Date.parse(sentAt);
  if (Number.isNaN(sentMs)) {
    return 0;
  }

  return sentMs + ACTIVATION_RESEND_MS - now;
}

function statusTone(status: EmployeeStatus) {
  if (status === "Pending") {
    return "amber" as const;
  }

  if (status === "Active") {
    return "teal" as const;
  }

  if (status === "Offboarded" || status === "Disabled") {
    return "red" as const;
  }

  return "slate" as const;
}

export function DraftEmployeesPage() {
  const [employees, setEmployees] = useState<EmployeeDirectoryItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [sendingId, setSendingId] = useState<string | null>(null);
  const [now, setNow] = useState(() => Date.now());
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");
  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [email, setEmail] = useState("");
  const [departmentId, setDepartmentId] = useState("");

  const refresh = useCallback(async () => {
    const rows = await listEmployees();
    setEmployees(rows);
  }, []);

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, []);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    refresh()
      .catch((cause: unknown) => {
        if (!cancelled) {
          setError(
            cause instanceof InternalApiError
              ? cause.message
              : "Could not load employees.",
          );
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [refresh]);

  async function onCreate(event: FormEvent) {
    event.preventDefault();
    setNotice("");
    setError("");

    const parsed = createEmployeeSchema.safeParse({
      firstName,
      lastName,
      email,
      departmentId,
    });
    if (!parsed.success) {
      setError(parsed.error.issues[0]?.message ?? "Check the required fields.");
      return;
    }

    setSubmitting(true);
    try {
      await createEmployee({
        firstName: parsed.data.firstName,
        lastName: parsed.data.lastName,
        email: parsed.data.email,
        departmentId: parsed.data.departmentId || null,
      });
      setFirstName("");
      setLastName("");
      setEmail("");
      setDepartmentId("");
      await refresh();
      setNotice("Pending account created. Send verification when ready.");
    } catch (cause) {
      setError(
        cause instanceof InternalApiError
          ? cause.message
          : "Could not create the employee.",
      );
    } finally {
      setSubmitting(false);
    }
  }

  async function onSend(employee: EmployeeDirectoryItem) {
    setNotice("");
    setError("");
    setSendingId(employee.employeeId);
    try {
      await sendActivation(employee.employeeId);
      await refresh();
      setNotice(`Verification email sent to ${employee.email}.`);
    } catch (cause) {
      setError(
        cause instanceof InternalApiError
          ? cause.message
          : "Could not send the verification email.",
      );
    } finally {
      setSendingId(null);
    }
  }

  return (
    <div className="space-y-6">
      <Panel
        title="Create pending account"
        sub="Creates a pending identity employee in PostgreSQL. No password. Verification is a separate send."
      >
        <form
          className="grid gap-4 p-5 md:grid-cols-2 xl:grid-cols-4"
          onSubmit={onCreate}
        >
          <label className="grid gap-1 text-xs font-semibold text-muted">
            First name *
            <input
              className="rounded-lg border border-asquare-border bg-transparent px-3 py-2 text-sm font-normal text-primary"
              value={firstName}
              onChange={(event) => setFirstName(event.target.value)}
              autoComplete="given-name"
              required
            />
          </label>
          <label className="grid gap-1 text-xs font-semibold text-muted">
            Last name *
            <input
              className="rounded-lg border border-asquare-border bg-transparent px-3 py-2 text-sm font-normal text-primary"
              value={lastName}
              onChange={(event) => setLastName(event.target.value)}
              autoComplete="family-name"
              required
            />
          </label>
          <label className="grid gap-1 text-xs font-semibold text-muted">
            Work email *
            <input
              className="rounded-lg border border-asquare-border bg-transparent px-3 py-2 text-sm font-normal text-primary"
              type="email"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              placeholder="name@a-square.org"
              autoComplete="email"
              required
            />
          </label>
          <label className="grid gap-1 text-xs font-semibold text-muted">
            Department (optional)
            <select
              className="rounded-lg border border-asquare-border bg-asquare-panel px-3 py-2 text-sm font-normal text-primary"
              value={departmentId}
              onChange={(event) => setDepartmentId(event.target.value)}
            >
              <option value="">None</option>
              {KNOWN_DEPARTMENTS.map((department) => (
                <option key={department.id} value={department.id}>
                  {department.label}
                </option>
              ))}
            </select>
          </label>
          <div className="md:col-span-2 xl:col-span-4">
            <button
              className="rounded-lg bg-asquare-secondary px-4 py-2 text-xs font-semibold text-on-primary disabled:cursor-not-allowed disabled:opacity-50"
              type="submit"
              disabled={submitting}
            >
              {submitting ? "Creating…" : "Create account"}
            </button>
            {notice ? (
              <p className="mt-3 text-sm text-muted" role="status">
                {notice}
              </p>
            ) : null}
            {error ? (
              <p className="mt-3 text-sm text-asquare-destructive" role="alert">
                {error}
              </p>
            ) : null}
          </div>
        </form>
      </Panel>

      <Panel
        title={
          <span className="flex items-center gap-2">
            <PageIcon page="employees" className="text-lg" />
            People directory
          </span>
        }
        sub="Loaded from PostgreSQL. Pending rows can send or resend activation mail after 5 minutes."
      >
        <div className="overflow-x-auto">
          <table className="w-full min-w-[720px]">
            <thead className="border-b border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
              <tr>
                <th className="px-5 py-3">Employee</th>
                <th>Department</th>
                <th>Status</th>
                <th>Verification</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr>
                  <td className="px-5 py-4 text-sm text-muted" colSpan={4}>
                    Loading employees…
                  </td>
                </tr>
              ) : null}
              {!loading && employees.length === 0 ? (
                <tr>
                  <td className="px-5 py-4 text-sm text-muted" colSpan={4}>
                    No employees yet.
                  </td>
                </tr>
              ) : null}
              {employees.map((employee) => {
                const remaining = remainingCooldown(
                  employee.lastActivationSentAt,
                  now,
                );
                const coolingDown = remaining > 0;
                const pending = employee.status === "Pending";

                return (
                  <tr
                    className="border-b border-asquare-border"
                    key={employee.employeeId}
                  >
                    <td className="px-5 py-4">
                      <p className="font-medium">
                        {employee.firstName} {employee.lastName}
                      </p>
                      <p className="text-xs text-subtle">{employee.email}</p>
                    </td>
                    <td>
                      <PageIcon
                        page={departmentIconKey(employee.departmentId)}
                        className="mr-2 text-sm"
                      />
                      {departmentLabel(employee.departmentId)}
                    </td>
                    <td>
                      <Badge tone={statusTone(employee.status)}>
                        {employee.status}
                      </Badge>
                    </td>
                    <td>
                      {pending ? (
                        <button
                          type="button"
                          disabled={coolingDown || sendingId === employee.employeeId}
                          className="rounded-lg bg-asquare-secondary px-3 py-2 text-xs font-semibold text-on-primary disabled:cursor-not-allowed disabled:opacity-50"
                          onClick={() => {
                            void onSend(employee);
                          }}
                        >
                          {coolingDown
                            ? `Retry in ${formatCountdown(remaining)}`
                            : sendingId === employee.employeeId
                              ? "Sending…"
                              : employee.lastActivationSentAt
                                ? "Resend verification"
                                : "Send verification"}
                        </button>
                      ) : (
                        <span className="text-xs text-subtle">
                          {employee.status}
                        </span>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </Panel>
    </div>
  );
}
