import type { DepartmentId } from "@/shared/types";
import type { Task } from "../types";

export function getTasksByDepartment(
  tasks: Task[],
  department: DepartmentId,
): Task[] {
  return tasks.filter((task) => task.department === department);
}
