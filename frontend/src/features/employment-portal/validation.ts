import { z } from "zod";
import { GENDERS, ROLE_CODES, type RoleCode } from "@/shared/lib/api";

// Limits follow the backend's column sizes (display name 200, work email 320) and its validation limits
// (job title 255, reason 1000). The backend stays the authority; this only saves a round trip.
const required = (label: string, max: number) =>
  z
    .string()
    .trim()
    .min(1, `${label} is required.`)
    .max(max, `${label} must be at most ${max} characters.`);

const guidField = z.string().uuid();

export const reasonSchema = required("Reason", 1000);
export const jobTitleSchema = required("Job title", 255);
export const displayNameSchema = required("Display name", 200);
export const workEmailSchema = required("Work email", 320).email(
  "Work email is invalid.",
);

export const assignableRoleCodes = ROLE_CODES.filter((code) => code !== "CEO");

/**
 * The backend's role-plan rules (`EmploymentPortalAggregateValidation.TryValidateRolePlan`): at least one role, no CEO
 * (handover only), no duplicates; Employee/HeadOfDepartment need a department, Administration must not have one.
 */
export function validateRolePlan(
  roles: readonly RoleCode[],
  departmentId: string,
): string | null {
  if (roles.length === 0) {
    return "Select at least one role.";
  }
  if (roles.includes("CEO")) {
    return "The CEO role may only be assigned through CEO handover.";
  }

  const needsDepartment = roles.some(
    (role) => role === "Employee" || role === "HeadOfDepartment",
  );
  const forbidsDepartment = roles.includes("Administration");
  if (needsDepartment && forbidsDepartment) {
    return "Administration cannot be combined with department roles.";
  }
  if (needsDepartment && !departmentId) {
    return "Employee and HeadOfDepartment require a department.";
  }
  if (forbidsDepartment && departmentId) {
    return "Administration must not have a department.";
  }
  return null;
}

/** Hire wizard step 1: identity and job. The employee number is assigned by the backend, not entered here. */
export const employeeDetailsSchema = z.object({
  displayName: displayNameSchema,
  workEmail: workEmailSchema,
  gender: z.enum(GENDERS, { message: "Select the employee's gender." }),
  hiredAt: z.string().min(1, "Hire date is required."),
  jobTitle: jobTitleSchema,
});

/** Hire wizard step 2: department and role plan (see also `validateRolePlan`). */
export const rolePlanSchema = z.object({
  departmentId: z.union([z.literal(""), guidField]),
  roles: z.array(z.enum(ROLE_CODES)),
});

/** Hire wizard step 3: optional committees, each with optional individual grants. */
export const committeePlanSchema = z.array(
  z.object({
    committeeId: guidField,
    grants: z.array(z.string().min(1)),
  }),
);

/** First failing message of a schema parse, or null. */
export function firstIssue<T>(
  result: z.SafeParseReturnType<unknown, T>,
): string | null {
  return result.success
    ? null
    : (result.error.issues[0]?.message ?? "Check the fields.");
}

/** `datetime-local` value → ISO-8601 instant, or null when it does not parse. */
export function toIsoInstant(localValue: string): string | null {
  const parsed = new Date(localValue);
  return Number.isNaN(parsed.getTime()) ? null : parsed.toISOString();
}
