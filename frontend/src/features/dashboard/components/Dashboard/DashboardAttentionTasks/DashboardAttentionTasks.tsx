import type { TaskDetail } from "@/shared/lib/api";
import { Panel, PanelLink } from "@/shared/components/ui";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import { DashboardTaskRow } from "./DashboardTaskRow";

interface DashboardAttentionTasksProps {
  tasks: TaskDetail[];
  nameOf: (employeeId: string) => string;
  loading: boolean;
}

export default function DashboardAttentionTasks({
  tasks,
  nameOf,
  loading,
}: DashboardAttentionTasksProps) {
  const { title, action, href, columns, empty } = DASHBOARD_CONTENT.tasks;
  const [task, owner, due, status] = columns;

  return (
    <Panel title={title} action={<PanelLink href={href}>{action}</PanelLink>}>
      <div className="overflow-x-auto">
        <table className="w-full min-w-[620px]">
          <thead className="border-y border-asquare-border bg-asquare-muted/40 text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
            <tr>
              <th scope="col" className="px-5 py-3">
                {task}
              </th>
              <th scope="col" className="px-3 py-3 ">
                {owner}
              </th>
              <th scope="col" className="px-3 py-3">
                {due}
              </th>
              <th scope="col" className="px-5 py-3">
                {status}
              </th>
            </tr>
          </thead>
          <tbody>
            {tasks.map((row) => (
              <DashboardTaskRow key={row.id} task={row} nameOf={nameOf} />
            ))}
          </tbody>
        </table>
      </div>
      {tasks.length === 0 && (
        <p className="px-5 py-6 text-center text-xs text-muted">
          {loading ? DASHBOARD_CONTENT.status.loading : empty}
        </p>
      )}
    </Panel>
  );
}
