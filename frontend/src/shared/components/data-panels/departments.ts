/** Seeded department ids (WellKnownDepartmentIds). Names on the wire come from the API; these only feed pickers. */
export const SEEDED_DEPARTMENTS = [
  {
    id: "10000000-0000-0000-0000-000000000001",
    label: "IT Solutions",
    key: "it",
  },
  {
    id: "10000000-0000-0000-0000-000000000002",
    label: "Marketing",
    key: "marketing",
  },
  {
    id: "10000000-0000-0000-0000-000000000003",
    label: "Events",
    key: "events",
  },
] as const;

export function seededDepartmentLabel(id: string | null | undefined): string {
  return (
    SEEDED_DEPARTMENTS.find((department) => department.id === id)?.label ?? "-"
  );
}
