"use client";

import { useState } from "react";
import {
  employmentApi,
  type EmploymentDetail,
  type RoleCode,
} from "@/shared/lib/api";
import { ActionDialog } from "./ActionDialog";
import { AddToCommitteeDialog } from "./components/AddToCommitteeDialog";
import { DEPARTMENTS } from "./departments";
import { RolePlanFields } from "./RolePlanFields";
import { Field, inputClass } from "./ui";
import {
  assignableRoleCodes,
  displayNameSchema,
  jobTitleSchema,
  validateRolePlan,
  workEmailSchema,
} from "./validation";

export type EmployeeAction =
  | { kind: "edit" }
  | { kind: "activate" }
  | { kind: "deactivate" }
  | { kind: "reactivate" }
  | { kind: "promote" }
  | { kind: "transfer" }
  | { kind: "revokeDepartment" }
  | { kind: "assignRole" }
  | { kind: "revokeRole"; roleCode: string }
  | { kind: "assignCommittee" }
  | { kind: "revokeCommittee"; membershipId: string; groupName: string }
  | { kind: "addStrike" }
  | { kind: "removeStrike"; strikeId: string };

interface Props {
  action: EmployeeAction;
  employee: EmploymentDetail;
  onSuccess: (employee: EmploymentDetail) => void;
  onConflict: () => void;
  onClose: () => void;
}

/** Renders the dialog for one lifecycle action. Every call sends the employee's current `rowVersion`. */
export function EmployeeActionDialog({ action, employee, ...rest }: Props) {
  const common = { ...rest };
  const { id, rowVersion } = employee;

  switch (action.kind) {
    case "edit":
      return <EditDialog employee={employee} {...common} />;
    case "reactivate":
      return <ReactivateDialog employee={employee} {...common} />;
    case "promote":
      return <PromoteDialog employee={employee} {...common} />;
    case "transfer":
      return <TransferDialog employee={employee} {...common} />;
    case "assignRole":
      return <AssignRoleDialog employee={employee} {...common} />;
    case "assignCommittee":
      return (
        <AddToCommitteeDialog
          employee={employee}
          onSuccess={rest.onSuccess}
          onClose={rest.onClose}
        />
      );
    case "activate":
      return (
        <ActionDialog
          {...common}
          title={`Activate ${employee.displayName}`}
          description={
            employee.hasActiveIdentityCredential
              ? "The employee has set up their sign-in credential. Activating lets them use the internal system."
              : "The backend only activates once the employee has completed the activation email and set a credential."
          }
          submitLabel="Activate"
          run={(reason, ids) =>
            employmentApi.activate(id, { rowVersion, reason }, ids)
          }
        />
      );
    case "deactivate":
      return (
        <ActionDialog
          {...common}
          title={`Deactivate ${employee.displayName}`}
          description="Deactivated employees lose access. Reactivation needs a job title and roles again."
          submitLabel="Deactivate"
          destructive
          run={(reason, ids) =>
            employmentApi.deactivate(id, { rowVersion, reason }, ids)
          }
        />
      );
    case "revokeDepartment":
      return (
        <ActionDialog
          {...common}
          title="Revoke department membership"
          description="Ends the employee's current department membership. Not allowed while they hold Employee or HeadOfDepartment."
          submitLabel="Revoke department"
          destructive
          run={(reason, ids) =>
            employmentApi.revokeDepartment(id, { rowVersion, reason }, ids)
          }
        />
      );
    case "revokeRole":
      return (
        <ActionDialog
          {...common}
          title={`Revoke ${action.roleCode}`}
          submitLabel="Revoke role"
          destructive
          run={(reason, ids) =>
            employmentApi.revokeRole(
              id,
              action.roleCode,
              { rowVersion, reason },
              ids,
            )
          }
        />
      );
    case "revokeCommittee":
      return (
        <ActionDialog
          {...common}
          title={`Leave ${action.groupName}`}
          submitLabel="Revoke membership"
          destructive
          run={(reason, ids) =>
            employmentApi.revokeCommittee(
              id,
              action.membershipId,
              { rowVersion, reason },
              ids,
            )
          }
        />
      );
    case "addStrike":
      return (
        <ActionDialog
          {...common}
          title={`Add strike to ${employee.displayName}`}
          description="Records a disciplinary strike on this employee's record."
          submitLabel="Add strike"
          destructive
          run={(reason, ids) =>
            employmentApi.addStrike(id, { rowVersion, reason }, ids)
          }
        />
      );
    case "removeStrike":
      return (
        <ActionDialog
          {...common}
          title="Remove strike"
          description="Permanently removes this disciplinary strike from the employee's record."
          submitLabel="Remove strike"
          destructive
          run={(reason, ids) =>
            employmentApi.removeStrike(
              id,
              action.strikeId,
              { rowVersion, reason },
              ids,
            )
          }
        />
      );
  }
}

type DialogProps = Omit<Props, "action">;

function EditDialog({ employee, ...rest }: DialogProps) {
  const [displayName, setDisplayName] = useState(employee.displayName);
  const [workEmail, setWorkEmail] = useState(employee.workEmail);

  const nameChanged = displayName.trim() !== employee.displayName;
  const emailChanged =
    workEmail.trim().toLowerCase() !== employee.workEmail.toLowerCase();

  return (
    <ActionDialog
      {...rest}
      title="Edit employee"
      description="The backend stores a single display name; there is no separate first/last name."
      submitLabel="Save changes"
      validate={() => {
        if (!nameChanged && !emailChanged) {
          return "Change the display name or the work email.";
        }
        if (nameChanged) {
          const name = displayNameSchema.safeParse(displayName);
          if (!name.success) return name.error.issues[0].message;
        }
        if (emailChanged) {
          const email = workEmailSchema.safeParse(workEmail);
          if (!email.success) return email.error.issues[0].message;
        }
        return null;
      }}
      run={(reason, ids) =>
        employmentApi.patch(
          employee.id,
          {
            rowVersion: employee.rowVersion,
            reason,
            ...(nameChanged ? { displayName: displayName.trim() } : {}),
            ...(emailChanged ? { workEmail: workEmail.trim() } : {}),
          },
          ids,
        )
      }
    >
      <Field label="Display name">
        <input
          required
          className={inputClass}
          maxLength={200}
          value={displayName}
          onChange={(e) => setDisplayName(e.target.value)}
        />
      </Field>
      <Field label="Work email">
        <input
          required
          className={inputClass}
          type="email"
          maxLength={320}
          value={workEmail}
          onChange={(e) => setWorkEmail(e.target.value)}
        />
      </Field>
    </ActionDialog>
  );
}

function ReactivateDialog({ employee, ...rest }: DialogProps) {
  const [jobTitle, setJobTitle] = useState(employee.currentJob?.jobTitle ?? "");
  const [departmentId, setDepartmentId] = useState("");
  const [roles, setRoles] = useState<RoleCode[]>([]);

  return (
    <ActionDialog
      {...rest}
      title={`Reactivate ${employee.displayName}`}
      description="Needs a fresh job title, department and role plan. The backend also requires the employee to still hold an active sign-in credential."
      submitLabel="Reactivate"
      validate={() => {
        const title = jobTitleSchema.safeParse(jobTitle);
        return title.success
          ? validateRolePlan(roles, departmentId)
          : title.error.issues[0].message;
      }}
      run={(reason, ids) =>
        employmentApi.reactivate(
          employee.id,
          {
            rowVersion: employee.rowVersion,
            jobTitle: jobTitle.trim(),
            departmentId: departmentId || null,
            roleAssignments: roles.map((roleCode) => ({ roleCode })),
            reason,
          },
          ids,
        )
      }
    >
      <Field label="Job title *">
        <input
          required
          className={inputClass}
          maxLength={255}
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
    </ActionDialog>
  );
}

function PromoteDialog({ employee, ...rest }: DialogProps) {
  const [jobTitle, setJobTitle] = useState(employee.currentJob?.jobTitle ?? "");

  return (
    <ActionDialog
      {...rest}
      title="Change job title"
      description="Records a promotion to a new job title."
      submitLabel="Promote"
      validate={() => {
        const title = jobTitleSchema.safeParse(jobTitle);
        return title.success ? null : title.error.issues[0].message;
      }}
      run={(reason, ids) =>
        employmentApi.promote(
          employee.id,
          {
            rowVersion: employee.rowVersion,
            jobTitle: jobTitle.trim(),
            reason,
          },
          ids,
        )
      }
    >
      <Field label="New job title *">
        <input
          required
          className={inputClass}
          maxLength={255}
          value={jobTitle}
          onChange={(e) => setJobTitle(e.target.value)}
        />
      </Field>
    </ActionDialog>
  );
}

function TransferDialog({ employee, ...rest }: DialogProps) {
  const [departmentId, setDepartmentId] = useState("");

  return (
    <ActionDialog
      {...rest}
      title="Transfer department"
      submitLabel="Transfer"
      validate={() =>
        departmentId ? null : "Select the destination department."
      }
      run={(reason, ids) =>
        employmentApi.transfer(
          employee.id,
          { rowVersion: employee.rowVersion, departmentId, reason },
          ids,
        )
      }
    >
      <Field label="Destination department *">
        <select
          required
          className={inputClass}
          value={departmentId}
          onChange={(e) => setDepartmentId(e.target.value)}
        >
          <option value="">Select…</option>
          {DEPARTMENTS.map((department) => (
            <option
              key={department.id}
              value={department.id}
              disabled={
                department.id === employee.currentDepartment?.departmentId
              }
            >
              {department.displayName}
            </option>
          ))}
        </select>
      </Field>
    </ActionDialog>
  );
}

function AssignRoleDialog({ employee, ...rest }: DialogProps) {
  const [roleCode, setRoleCode] = useState<RoleCode | "">("");
  const [departmentId, setDepartmentId] = useState(
    employee.currentDepartment?.departmentId ?? "",
  );
  const activeRoleCodes = new Set(
    employee.roleHistory.filter((role) => !role.endedAt).map((role) => role.roleCode),
  );
  const globalEmployeeAllowed = activeRoleCodes.has("Administration");
  const needsDepartment =
    roleCode === "HeadOfDepartment" ||
    (roleCode === "Employee" && !globalEmployeeAllowed);

  return (
    <ActionDialog
      {...rest}
      title="Assign role"
      submitLabel="Assign role"
      validate={() => {
        if (!roleCode) return "Select a role.";
        if (needsDepartment && !departmentId) return "Select a department.";
        return null;
      }}
      run={(reason, ids) =>
        employmentApi.assignRole(
          employee.id,
          {
            rowVersion: employee.rowVersion,
            roleCode: roleCode as RoleCode,
            scopeDepartmentId:
              roleCode === "HeadOfDepartment" && departmentId
                ? departmentId
                : null,
            departmentId:
              roleCode === "Employee" || roleCode === "HeadOfDepartment"
                ? departmentId || null
                : null,
            reason,
          },
          ids,
        )
      }
    >
      <Field
        label="Role *"
        hint="The CEO role can only be assigned through CEO handover."
      >
        <select
          required
          className={inputClass}
          value={roleCode}
          onChange={(e) => setRoleCode(e.target.value as RoleCode | "")}
        >
          <option value="">Select…</option>
          {assignableRoleCodes.map((code) => (
            <option key={code} value={code}>
              {code}
            </option>
          ))}
        </select>
      </Field>
      {roleCode === "Employee" || roleCode === "HeadOfDepartment" ? (
        <Field
          label="Department"
          hint={
            employee.currentDepartment
              ? "Role scope uses the employee's active department. Transfer the employee first to change it."
              : globalEmployeeAllowed && roleCode === "Employee"
                ? "Global Administration employees may keep no department."
                : "Assigns the employee to this department together with the role."
          }
        >
          <select
            required={needsDepartment}
            className={inputClass}
            value={departmentId}
            onChange={(e) => setDepartmentId(e.target.value)}
          >
            <option value="">
              {globalEmployeeAllowed && roleCode === "Employee" ? "Global / no department" : "Select..."}
            </option>
            {DEPARTMENTS.map((department) => (
              <option
                key={department.id}
                value={department.id}
                disabled={
                  employee.currentDepartment !== null &&
                  employee.currentDepartment.departmentId !== department.id
                }
              >
                {department.displayName}
              </option>
            ))}
          </select>
        </Field>
      ) : null}
    </ActionDialog>
  );
}
