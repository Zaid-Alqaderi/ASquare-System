import type { DepartmentId } from "@/shared/types";

export type TaskStatus =
  | "Added"
  | "Viewed"
  | "Approved"
  | "In Progress"
  | "Done"
  | "Delayed";
export type TaskPriority = "High" | "Medium" | "Low";

export interface Task {
  id: string;
  title: string;
  department: DepartmentId;
  assignee: string;
  project: string;
  priority: TaskPriority;
  deadline: string;
  status: TaskStatus;
  viewed: boolean;
}
