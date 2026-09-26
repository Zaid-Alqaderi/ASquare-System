import { departments } from "@/shared/config/departments.config";
import type { DepartmentId } from "@/shared/types";

/** Display name of a department, e.g. "Event Planning". */
export function getDepartmentName(id: DepartmentId): string {
  return departments.find((department) => department.id === id)?.name ?? id;
}

/** Brand colour of a department, used for accents and calendar markers. */
export function getDepartmentColor(id: DepartmentId): string {
  return (
    departments.find((department) => department.id === id)?.color ??
    "var(--asquare-accent)"
  );
}
