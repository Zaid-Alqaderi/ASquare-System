import { TASKS } from "@/features/work";
import { Panel, PanelLink } from "@/shared/components/ui";
import { DASHBOARD_TASK_LIMIT } from "@/features/dashboard/config";
import { DASHBOARD_CONTENT } from "@/features/dashboard/content";
import { DashboardTaskRow } from "./DashboardTaskRow";

export default function DashboardAttentionTasks() {
  const { title, action, href, columns } = DASHBOARD_CONTENT.tasks;
  const [task, owner, due, status] = columns;

  return (
    <Panel title={title} action={<PanelLink href={href}>{action}</PanelLink>}>
      <div className="overflow-x-auto">
        <table className="w-full min-w-[620px]">
          <thead className="border-y border-asquare-border bg-asquare-muted/40 text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
            <tr>
              <th scope="col" className="px-5 py-3">{task}</th>
              <th scope="col" className="px-3 py-3">{owner}</th>
              <th scope="col" className="px-3 py-3">{due}</th>
              <th scope="col" className="px-5 py-3">{status}</th>
            </tr>
          </thead>
          <tbody>
            {TASKS.slice(0, DASHBOARD_TASK_LIMIT).map((row) => (
              <DashboardTaskRow key={row.id} task={row} />
            ))}
          </tbody>
        </table>
      </div>
    </Panel>
  );
}
