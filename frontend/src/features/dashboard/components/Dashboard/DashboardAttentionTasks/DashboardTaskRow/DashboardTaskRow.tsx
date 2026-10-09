import { workflowTone } from "@/features/work";
import { Avatar, Badge, DepartmentDot, ProfileAvatarLink } from "@/shared/components/ui";
import {
  formatInstant,
  humanize,
} from "@/shared/components/data-panels/format";
import { seededDepartmentLabel } from "@/shared/components/data-panels/departments";
import type { TaskDetail } from "@/shared/lib/api";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import {
  activeAssignments,
  taskDepartmentKeys,
} from "@/features/dashboard/utils";

interface DashboardTaskRowProps {
  task: TaskDetail;
  nameOf: (employeeId: string) => string;
}

export default function DashboardTaskRow({
  task,
  nameOf,
}: DashboardTaskRowProps) {
  const urgent = task.timelineStatus === "Overdue";
  const assignments = activeAssignments(task);
  const owner = assignments[0]
    ? nameOf(assignments[0].assigneeEmployeeId)
    : null;
  const extraOwners = assignments.length - 1;
  const departmentKey = taskDepartmentKeys(task)[0];
  const departmentId = assignments.find(
    (assignment) => assignment.assigneeDepartmentIdSnapshot,
  )?.assigneeDepartmentIdSnapshot;

  return (
    <tr className="border-b border-asquare-border transition-colors duration-200 last:border-0 hover:bg-asquare-muted/40">
      <td className="px-5 py-3.5">
        <p className="font-medium">{task.title}</p>
        <p className="mt-1 flex items-center text-xs text-muted">
          {departmentKey && <DepartmentDot id={departmentKey} />}
          {departmentKey && `${seededDepartmentLabel(departmentId)} · `}
          {task.priority} priority
        </p>
      </td>
      <td className="px-3 py-3.5">
        <div className="flex items-center gap-2 text-muted">
          <ProfileAvatarLink employeeId={assignments[0]?.assigneeEmployeeId}>
            <Avatar
              name={owner ?? DASHBOARD_CONTENT.tasks.unassigned}
              employeeId={assignments[0]?.assigneeEmployeeId}
            />
          </ProfileAvatarLink>
          <span className="whitespace-nowrap text-xs">
            {owner ?? DASHBOARD_CONTENT.tasks.unassigned}
            {extraOwners > 0 && ` +${extraOwners}`}
          </span>
        </div>
      </td>
      <td
        className={`px-3 py-3.5 text-xs tabular-nums ${urgent ? "font-semibold text-primary" : "text-muted"}`}
      >
        {formatInstant(task.deadlineAt, task.timeZoneId)}
      </td>
      <td className="px-5 py-3.5">
        <Badge tone={urgent ? "red" : workflowTone[task.workflowStatus]} dot>
          {urgent ? "Overdue" : humanize(task.workflowStatus)}
        </Badge>
      </td>
    </tr>
  );
}
