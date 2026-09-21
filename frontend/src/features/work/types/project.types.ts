import type { DepartmentId } from "@/shared/types";

export type ProjectStatus =
  | "Planning"
  | "Active"
  | "On Hold"
  | "Completed"
  | "Delayed";

export interface Project {
  id: string;
  name: string;
  department: DepartmentId;
  manager: string;
  deadline: string;
  progress: number;
  status: ProjectStatus;
  team: number;
}
