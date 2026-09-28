import Link from "next/link";
import { workflowTone } from "@/features/work";
import { Badge } from "@/shared/components/ui";
import {
  formatInstant,
  humanize,
} from "@/shared/components/data-panels/format";
import type { TaskDetail } from "@/shared/lib/api";
import { PROFILE_TASKS_HREF } from "../../config";
import { PROFILE_CONTENT } from "../../content";

interface ProfileTasksProps {
  tasks: TaskDetail[];
  loading: boolean;
  failed: boolean;
  onNavigate?: () => void;
}

export default function ProfileTasks({
  tasks,
  loading,
  failed,
  onNavigate,
}: ProfileTasksProps) {
  const { title, action, empty, error } = PROFILE_CONTENT.tasks;

  return (
    <section aria-label={title}>
      <div className="mb-2 flex items-center justify-between">
        <h3 className="text-sm font-semibold">{title}</h3>
        <Link
          href={PROFILE_TASKS_HREF}
          onClick={onNavigate}
          className="text-xs font-semibold text-asquare-primary transition-colors hover:text-asquare-accent"
        >
          {action}
        </Link>
      </div>
      {tasks.length === 0 ? (
        <p className="rounded-lg bg-asquare-muted/50 px-3 py-4 text-center text-xs text-muted">
          {loading ? PROFILE_CONTENT.status.loading : failed ? error : empty}
        </p>
      ) : (
        <ul className="divide-y divide-asquare-border rounded-lg border border-asquare-border">
          {tasks.map((task) => {
            const overdue = task.timelineStatus === "Overdue";
            return (
              <li
                key={task.id}
                className="flex items-start justify-between gap-3 px-3 py-2.5"
              >
                <div className="min-w-0">
                  <p className="truncate text-sm font-medium">{task.title}</p>
                  <p
                    className={`mt-0.5 text-xs tabular-nums ${overdue ? "font-semibold text-primary" : "text-muted"}`}
                  >
                    {formatInstant(task.deadlineAt, task.timeZoneId)}
                  </p>
                </div>
                <Badge
                  tone={overdue ? "red" : workflowTone[task.workflowStatus]}
                  dot
                >
                  {overdue ? "Overdue" : humanize(task.workflowStatus)}
                </Badge>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}
