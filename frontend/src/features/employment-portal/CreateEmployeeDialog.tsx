"use client";

import { useState, type FormEvent } from "react";
import {
  employmentApi,
  type EmploymentCreateResult,
  type RoleCode,
} from "@/shared/lib/api";
import { describeError, shouldRotateIds } from "./errors";
import { RolePlanFields } from "./RolePlanFields";
import { useMutationIds } from "./useMutationIds";
import {
  createEmployeeSchema,
  firstIssue,
  toIsoInstant,
  validateRolePlan,
} from "./validation";
import {
  Field,
  inputClass,
  Modal,
  primaryButtonClass,
  secondaryButtonClass,
} from "./ui";

function nowLocalValue() {
  const now = new Date();
  now.setMinutes(now.getMinutes() - now.getTimezoneOffset());
  return now.toISOString().slice(0, 16);
}

/** Hire form: `POST /employment/employees` with the correlation and operation headers. */
export function CreateEmployeeDialog({
  onCreated,
  onClose,
}: {
  onCreated: (result: EmploymentCreateResult) => void;
  onClose: () => void;
}) {
  const ids = useMutationIds();
  const [employeeNumber, setEmployeeNumber] = useState("");
  const [displayName, setDisplayName] = useState("");
  const [workEmail, setWorkEmail] = useState("");
  const [hiredAt, setHiredAt] = useState(nowLocalValue);
  const [jobTitle, setJobTitle] = useState("");
  const [departmentId, setDepartmentId] = useState("");
  const [roles, setRoles] = useState<RoleCode[]>([]);
  const [reason, setReason] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState("");

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError("");

    const parsed = createEmployeeSchema.safeParse({
      employeeNumber,
      displayName,
      workEmail,
      hiredAt,
      jobTitle,
      departmentId,
      roles,
      reason,
    });
    const hiredAtIso = toIsoInstant(hiredAt);
    const problem =
      firstIssue(parsed) ??
      (hiredAtIso
        ? validateRolePlan(roles, departmentId)
        : "Hire date is invalid.");
    if (problem || !parsed.success || !hiredAtIso) {
      setError(problem ?? "Check the fields.");
      return;
    }

    setSubmitting(true);
    try {
      const result = await employmentApi.create(
        {
          employeeNumber: parsed.data.employeeNumber,
          displayName: parsed.data.displayName,
          workEmail: parsed.data.workEmail,
          hiredAt: hiredAtIso,
          jobTitle: parsed.data.jobTitle,
          departmentId: parsed.data.departmentId || null,
          initialRoleAssignments: parsed.data.roles.map((roleCode) => ({
            roleCode,
          })),
          reason: parsed.data.reason,
        },
        ids.current(),
      );
      ids.rotate();
      onCreated(result);
    } catch (cause) {
      if (shouldRotateIds(cause)) {
        ids.rotate();
      }
      setError(describeError(cause, "Could not create the employee."));
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <Modal
      title="New employee"
      description="Creates a PendingOnboarding employee and emails them an activation link."
      onClose={onClose}
    >
      <form className="grid gap-4" onSubmit={onSubmit}>
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Employee number *">
            <input
              className={inputClass}
              value={employeeNumber}
              onChange={(e) => setEmployeeNumber(e.target.value)}
            />
          </Field>
          <Field label="Hired at *">
            <input
              className={inputClass}
              type="datetime-local"
              value={hiredAt}
              onChange={(e) => setHiredAt(e.target.value)}
            />
          </Field>
        </div>
        <Field
          label="Display name *"
          hint="One full name; the backend does not store first and last name separately."
        >
          <input
            className={inputClass}
            value={displayName}
            onChange={(e) => setDisplayName(e.target.value)}
            autoComplete="off"
          />
        </Field>
        <Field label="Work email *">
          <input
            className={inputClass}
            type="email"
            value={workEmail}
            onChange={(e) => setWorkEmail(e.target.value)}
            autoComplete="off"
          />
        </Field>
        <Field label="Job title *">
          <input
            className={inputClass}
            value={jobTitle}
            onChange={(e) => setJobTitle(e.target.value)}
          />
        </Field>
        <RolePlanFields
          roles={roles}
          onRolesChange={setRoles}
          departmentId={departmentId}
          onDepartmentChange={setDepartmentId}
        />
        <Field
          label="Reason *"
          hint="Recorded in the employee's audit history."
        >
          <textarea
            className={inputClass}
            rows={2}
            maxLength={1000}
            value={reason}
            onChange={(e) => setReason(e.target.value)}
          />
        </Field>
        {error ? (
          <p className="text-sm text-asquare-destructive" role="alert">
            {error}
          </p>
        ) : null}
        <div className="flex justify-end gap-2">
          <button
            type="button"
            className={secondaryButtonClass}
            onClick={onClose}
            disabled={submitting}
          >
            Cancel
          </button>
          <button
            type="submit"
            className={primaryButtonClass}
            disabled={submitting}
          >
            {submitting ? "Creating…" : "Create employee"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
