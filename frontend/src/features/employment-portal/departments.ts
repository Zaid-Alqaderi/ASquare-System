/**
 * The three seeded departments. Ids, codes and display names are the backend's (Organization seed);
 * there is no endpoint that lists departments, so the picker options are fixed here.
 */
export const DEPARTMENTS = [
  {
    id: "10000000-0000-0000-0000-000000000001",
    code: "IT_SOLUTIONS",
    displayName: "IT Solutions",
  },
  {
    id: "10000000-0000-0000-0000-000000000002",
    code: "MARKETING",
    displayName: "Marketing",
  },
  {
    id: "10000000-0000-0000-0000-000000000003",
    code: "EVENTS",
    displayName: "Events",
  },
] as const;

/** Seeded committee (organizational group). No endpoint lists groups, so only this id is known. */
export const ADMINISTRATION_COMMITTEE = {
  id: "30000000-0000-0000-0000-000000000001",
  displayName: "Administration Committee",
} as const;

/** Display name for a department: the backend's own name when the response carries it, else the seed, else the code. */
export function departmentName(
  departmentId: string | null,
  fallback?: { displayName?: string | null; code?: string | null },
): string {
  if (!departmentId) {
    return "None";
  }

  return (
    fallback?.displayName ||
    DEPARTMENTS.find((department) => department.id === departmentId)
      ?.displayName ||
    fallback?.code ||
    "Unknown department"
  );
}
