import { SidePanel } from "@/shared/components/ui";
import { TaskDetailPanel as GlobalTaskDetailPanel } from "@/features/work/components/Tasks/TaskDetailPanel";
import type { ProfileListItem, TaskDetail } from "@/shared/lib/api";

/**
 * The board's task-click overlay. This wraps the SAME task detail component the global Task Management feature
 * uses (`features/work/components/Tasks/TaskDetailPanel`) rather than a project-local re-implementation (D-041
 * Part 5) — `SidePanel` only supplies the "opened in context, not a route change" chrome around it.
 */
export function TaskDetailPanel({
  task,
  people,
  nameOf,
  myEmployeeId,
  onClose,
  onChanged,
}: {
  task: TaskDetail;
  people: ProfileListItem[];
  nameOf: (employeeId: string | null | undefined) => string;
  myEmployeeId: string | null;
  onClose: () => void;
  onChanged: (task: TaskDetail) => void;
}) {
  return (
    <SidePanel title={task.title} onClose={onClose}>
      <GlobalTaskDetailPanel
        task={task}
        people={people}
        nameOf={nameOf}
        myEmployeeId={myEmployeeId}
        onChanged={onChanged}
      />
    </SidePanel>
  );
}
