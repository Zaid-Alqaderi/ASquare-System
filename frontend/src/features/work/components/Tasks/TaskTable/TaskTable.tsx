import { PageTitle, Panel } from "@/shared/components/ui";
import { TASK_TABLE_CONTENT } from "@/features/work/content";
import type { Task } from "@/features/work/types";
import { TaskRow } from "./TaskRow";

interface TaskTableProps {
  rows: Task[];
  title: string;
  sub?: string;
}

/** Task list panel; reused by the Tasks page and department pages. */
export default function TaskTable({ rows, title, sub }: TaskTableProps) {
  const [task, department, owner, priority, deadline, status] =
    TASK_TABLE_CONTENT.columns;

  return (
    <Panel
      title={<PageTitle page="tasks">{title}</PageTitle>}
      sub={sub}
      action={
        <button className="text-xs font-semibold text-asquare-primary">
          {TASK_TABLE_CONTENT.filterLabel}
        </button>
      }
    >
      <div className="overflow-x-auto">
        <table className="w-full min-w-[720px]">
          <thead className="border-b border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
            <tr>
              <th className="px-5 py-3">{task}</th>
              <th>{department}</th>
              <th>{owner}</th>
              <th>{priority}</th>
              <th>{deadline}</th>
              <th>{status}</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <TaskRow key={row.id} task={row} />
            ))}
          </tbody>
        </table>
      </div>
    </Panel>
  );
}
