import { TASKS, TaskTable, getTasksByDepartment } from "@/features/work";
import type { DepartmentId } from "@/shared/types";
import { DEPARTMENT_CONTENT } from "@/features/departments/content";

interface DepartmentTasksProps {
  departmentId: DepartmentId;
}

export default function DepartmentTasks({ departmentId }: DepartmentTasksProps) {
  return (
    <TaskTable
      rows={getTasksByDepartment(TASKS, departmentId)}
      title={DEPARTMENT_CONTENT.tasksTitle}
    />
  );
}
