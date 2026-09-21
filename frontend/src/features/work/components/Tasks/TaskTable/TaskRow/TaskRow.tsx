import { Badge, PageIcon } from "@/shared/components/ui";
import { getDepartmentName } from "@/shared/helpers/department.helpers";
import { statusTone } from "@/shared/helpers/status-tone.helpers";
import type { Task } from "@/features/work/types";

interface TaskRowProps {
  task: Task;
}

export default function TaskRow({ task }: TaskRowProps) {
  return (
    <tr className="border-b border-asquare-border last:border-0">
      <td className="px-5 py-4">
        <p className="font-medium">{task.title}</p>
        <p className="text-xs text-subtle">
          {task.id} · {task.project}
        </p>
      </td>
      <td className="text-xs">
        <PageIcon page={task.department} className="mr-2 text-sm" />
        {getDepartmentName(task.department)}
      </td>
      <td>{task.assignee}</td>
      <td>
        <Badge tone={statusTone(task.priority)}>{task.priority}</Badge>
      </td>
      <td className="text-xs text-muted">{task.deadline}</td>
      <td>
        <Badge tone={statusTone(task.status)}>{task.status}</Badge>
      </td>
    </tr>
  );
}
