"use client";

import type { RoleCode } from "@/shared/lib/api";
import { DEPARTMENTS } from "./departments";
import { assignableRoleCodes } from "./validation";
import { Field, inputClass } from "./ui";

/** Department + role picker shared by hire and reactivate (both send a department and a role plan). */
export function RolePlanFields({
  roles,
  onRolesChange,
  departmentId,
  onDepartmentChange,
}: {
  roles: RoleCode[];
  onRolesChange: (roles: RoleCode[]) => void;
  departmentId: string;
  onDepartmentChange: (departmentId: string) => void;
}) {
  function toggle(role: RoleCode) {
    onRolesChange(
      roles.includes(role)
        ? roles.filter((item) => item !== role)
        : [...roles, role],
    );
  }

  return (
    <>
      <Field
        label="Department"
        hint="Required for Employee / HeadOfDepartment; must be empty for Administration."
      >
        <select
          required={roles.some(
            (role) => role === "Employee" || role === "HeadOfDepartment",
          )}
          className={inputClass}
          value={departmentId}
          onChange={(event) => onDepartmentChange(event.target.value)}
        >
          <option value="">None</option>
          {DEPARTMENTS.map((department) => (
            <option key={department.id} value={department.id}>
              {department.displayName}
            </option>
          ))}
        </select>
      </Field>
      <fieldset className="grid gap-2 text-xs font-semibold text-muted">
        <legend className="mb-1">Roles *</legend>
        {assignableRoleCodes.map((role) => (
          <label
            key={role}
            className="flex items-center gap-2 font-normal text-primary"
          >
            <input
              type="checkbox"
              checked={roles.includes(role)}
              onChange={() => toggle(role)}
            />
            {role}
          </label>
        ))}
        <span className="text-[11px] font-normal text-subtle">
          The CEO role can only be assigned through CEO handover.
        </span>
      </fieldset>
    </>
  );
}
