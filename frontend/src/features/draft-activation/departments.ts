export const KNOWN_DEPARTMENTS = [
  {
    id: "10000000-0000-0000-0000-000000000001",
    key: "it",
    label: "IT",
  },
  {
    id: "10000000-0000-0000-0000-000000000002",
    key: "marketing",
    label: "Marketing",
  },
  {
    id: "10000000-0000-0000-0000-000000000003",
    key: "events",
    label: "Event Planning",
  },
] as const;

export type KnownDepartmentId = (typeof KNOWN_DEPARTMENTS)[number]["id"];

export function departmentLabel(departmentId: string | null): string {
  if (!departmentId) {
    return "None";
  }

  return (
    KNOWN_DEPARTMENTS.find((department) => department.id === departmentId)
      ?.label ?? "None"
  );
}

export function departmentIconKey(departmentId: string | null): string {
  return (
    KNOWN_DEPARTMENTS.find((department) => department.id === departmentId)
      ?.key ?? "employees"
  );
}
