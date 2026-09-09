import { Badge, DepartmentDot, Metric, Panel } from "@/shared/components/ui";
import { departments } from "@/shared/config/departments.config";
import { tasks } from "@/shared/data/mock-data";
import { meetings } from "@/shared/data/mock-data";

export function Dashboard() {
  return (
    <div className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Metric label="Active projects" value="24" delta="+3 this month" />
        <Metric label="Pending tasks" value="42" delta="8 due today" />
        <Metric label="Completed tasks" value="186" delta="+12% vs Aug" />
        <Metric
          label="Budget remaining"
          value="$68,400"
          delta="61% available"
        />
      </div>
      <div className="grid gap-6 xl:grid-cols-[1.45fr_1fr]">
        <Panel
          title="Tasks needing attention"
          action={
            <button className="text-xs font-semibold text-asquare-primary">
              View all →
            </button>
          }
        >
          <div className="overflow-x-auto">
            <table className="w-full min-w-155">
              <thead className="border-b border-asquare-border text-left text-[11px] font-semibold uppercase tracking-wider text-muted">
                <tr>
                  <th className="px-5 py-3">Task</th>
                  <th>Owner</th>
                  <th>Due</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {tasks.slice(0, 4).map((t) => (
                  <tr
                    key={t.id}
                    className="border-b border-asquare-border last:border-0"
                  >
                    <td className="px-5 py-3">
                      <p className="font-medium">{t.title}</p>
                      <p className="mt-1 text-xs text-muted">
                        <DepartmentDot id={t.department} />
                        {t.project}
                      </p>
                    </td>
                    <td className="text-subtle">{t.assignee}</td>
                    <td className="text-xs text-subtle">{t.deadline}</td>
                    <td>
                      <Badge>{t.status}</Badge>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>
        <Panel
          title="Upcoming meetings"
          action={
            <button className="text-xs font-semibold text-asquare-primary">
              Calendar →
            </button>
          }
        >
          <div className="divide-y divide-asquare-border px-5">
            {meetings.slice(0, 3).map((m) => (
              <div key={m.id} className="flex gap-3 py-4">
                <div className="w-10 rounded-lg bg-asquare-muted pt-1 text-center text-xs font-semibold text-asquare-primary">
                  <div className="text-[10px]">SEP</div>
                  <div className="text-base">
                    {m.date === "Today" ? "01" : "03"}
                  </div>
                </div>
                <div>
                  <p className="font-medium">{m.title}</p>
                  <p className="mt-1 text-xs text-muted">
                    {m.time} · {m.type}
                  </p>
                </div>
              </div>
            ))}
          </div>
        </Panel>
      </div>
      <section>
        <div className="mb-3 flex items-center justify-between">
          <h2 className="font-semibold">Department overview</h2>
          <button className="text-xs font-semibold text-asquare-primary">
            All departments →
          </button>
        </div>
        <div className="grid gap-4 lg:grid-cols-3">
          {departments.map((d, i) => (
            <div className="rounded-xl border border-asquare-border bg-asquare-panel p-5 shadow-card" key={d.id}>
              <div className="flex items-center justify-between">
                <div className="flex items-center gap-2">
                  <span
                    className="h-3 w-3 rounded-full"
                    style={{ background: d.color }}
                  />
                  <b>{d.name}</b>
                </div>
                <span className="text-xs text-muted">View →</span>
              </div>
              <p className="mt-3 min-h-10 text-xs leading-5 text-subtle">
                {d.description}
              </p>
              <div className="mt-5 grid grid-cols-3 border-t border-asquare-border pt-4 text-center">
                <div>
                  <b>{[17, 14, 11][i]}</b>
                  <p className="mt-1 text-[10px] text-muted">Tasks</p>
                </div>
                <div>
                  <b>{[7, 8, 9][i]}</b>
                  <p className="mt-1 text-[10px] text-muted">Projects</p>
                </div>
                <div>
                  <b>{[3, 2, 4][i]}</b>
                  <p className="mt-1 text-[10px] text-muted">Meetings</p>
                </div>
              </div>
            </div>
          ))}
        </div>
      </section>
    </div>
  );
}
