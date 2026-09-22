import type { DepartmentId } from "@/shared/types";

export interface DepartmentOverview {
  department: DepartmentId;
  tasks: number;
  projects: number;
  meetings: number;
}
