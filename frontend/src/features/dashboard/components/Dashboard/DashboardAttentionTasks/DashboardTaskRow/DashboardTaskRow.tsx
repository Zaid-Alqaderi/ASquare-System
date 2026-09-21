import type { Task } from "@/features/work";
import { Avatar, Badge, DepartmentDot } from "@/shared/components/ui";
import { statusTone } from "@/shared/helpers/status-tone.helpers";

interface DashboardTaskRowProps {
  task: Task;
}

export default function DashboardTaskRow({ task }: DashboardTaskRowProps) {
  const urgent = task.status === "Delayed" || task.deadline.startsWith("Today");

  return (
    <tr className="border-b border-asquare-border transition-colors duration-200 last:border-0 hover:bg-asquare-muted/40">
      <td className="px-5 py-3.5">
        <p className="font-medium">{task.title}</p>
        <p className="mt-1 flex items-center text-xs text-muted">
          <DepartmentDot id={task.department} />
          {task.project}
        </p>
      </td>
      <td className="px-3 py-3.5">
        <div className="flex items-center gap-2 text-muted">
          <Avatar name={task.assignee} />
          <span className="whitespace-nowrap text-xs">{task.assignee}</span>
        </div>
      </td>
      <td
        className={`px-3 py-3.5 text-xs tabular-nums ${urgent ? "font-semibold text-primary" : "text-muted"}`}
      >
        {task.deadline}
      </td>
      <td className="px-5 py-3.5">
        <Badge tone={statusTone(task.status)} dot>
          {task.status}
        </Badge>
      </td>
    </tr>
  );
}
