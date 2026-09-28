"use client";

import { useEffect, useMemo, useState } from "react";
import { FiClock } from "react-icons/fi";
import { Badge } from "@/shared/components/ui";
import { Notice } from "@/shared/components/data-panels/Notice";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { api, collectPages, describeApiError } from "@/shared/lib/api";
import type { TaskDetail } from "@/shared/lib/api";

// The tasks endpoint caps pageSize at 100 (like every other list endpoint); this tab collects a project's whole
// task set with a paging loop instead of one oversized request. See useProjectBoard.ts for the same pattern.
const TASK_PAGE_SIZE = 100;
const TASK_MAX_PAGES = 20;
import { timelineTone } from "@/features/work/components/Tasks/tasks.utils";
import { TaskDetailPanel } from "../BoardTab/TaskDetailPanel";

const TONE_DOT = {
  slate: "bg-subtle",
  teal: "bg-asquare-primary",
  amber: "bg-asquare-warning",
  red: "bg-asquare-destructive",
  violet: "bg-asquare-accent",
  green: "bg-asquare-success",
} as const;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

function dayKey(iso: string): string {
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? iso : date.toISOString().slice(0, 10);
}

function formatDayHeading(key: string): string {
  const [year, month, day] = key.split("-").map(Number);
  if (!year || !month || !day) return key;
  return new Date(year, month - 1, day).toLocaleDateString("en-US", {
    weekday: "short",
    month: "short",
    day: "numeric",
    year: "numeric",
  });
}

function formatTime(iso: string): string {
  const date = new Date(iso);
  return Number.isNaN(date.getTime())
    ? "-"
    : date.toLocaleTimeString("en-US", { hour: "numeric", minute: "2-digit" });
}

/**
 * A deadline agenda for this project's Tasks (D-041 Part 5). Calendar's own rendering
 * (`features/calendar/components/Calendar/Calendar.tsx`) has no exported sub-components to import — it is a
 * single self-contained page over `calendar_entries`, which has no `project_id` and doesn't model Tasks — so this
 * matches its day-grouped, dot-marker visual language rather than importing pieces that don't exist as imports.
 * Clicking a task opens the same global task detail component the Board tab uses, not a separate view.
 */
export function CalendarTab({ projectId }: { projectId: string }) {
  const directory = useEmployeeDirectory();
  const [tasks, setTasks] = useState<TaskDetail[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [truncated, setTruncated] = useState(false);
  const [openId, setOpenId] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    collectPages(
      (page) =>
        api.tasks.list(
          { projectId, page, pageSize: TASK_PAGE_SIZE, includeArchived: false },
          controller.signal,
        ),
      TASK_MAX_PAGES,
    )
      .then((result) => {
        setTasks(result.items);
        setTruncated(result.truncated);
      })
      .catch((caught) => {
        if (!isAbort(caught)) {
          setError(describeApiError(caught, "This project's tasks could not be loaded."));
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [projectId]);

  const days = useMemo(() => {
    const byDay = new Map<string, TaskDetail[]>();
    for (const task of tasks) {
      const key = dayKey(task.deadlineAt);
      const bucket = byDay.get(key);
      if (bucket) bucket.push(task);
      else byDay.set(key, [task]);
    }
    return [...byDay.entries()]
      .sort(([a], [b]) => a.localeCompare(b))
      .map(([key, dayTasks]) => ({
        key,
        tasks: dayTasks.sort((a, b) => a.deadlineAt.localeCompare(b.deadlineAt)),
      }));
  }, [tasks]);

  const openTask = tasks.find((task) => task.id === openId) ?? null;

  if (loading) {
    return (
      <div className="space-y-2" aria-hidden>
        {Array.from({ length: 3 }).map((_, index) => (
          <div
            key={index}
            className="h-20 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
          />
        ))}
      </div>
    );
  }

  if (error) return <Notice tone="error">{error}</Notice>;

  if (days.length === 0) {
    return (
      <p className="rounded-xl border border-dashed border-asquare-border px-4 py-10 text-center text-xs text-subtle">
        No tasks with a deadline in this project yet.
      </p>
    );
  }

  return (
    <>
      {truncated && (
        <Notice tone="warning">
          This project has more tasks than could be loaded; some may be missing from
          this agenda.
        </Notice>
      )}
      <div className="divide-y divide-asquare-border overflow-hidden rounded-xl border border-asquare-border bg-asquare-panel shadow-card">
        {days.map((day) => (
          <div key={day.key}>
            <div className="bg-asquare-muted/40 px-4 py-2 text-[11px] font-semibold uppercase tracking-wide text-subtle">
              {formatDayHeading(day.key)}
            </div>
            {day.tasks.map((task) => (
              <button
                key={task.id}
                type="button"
                onClick={() => setOpenId(task.id)}
                className="flex w-full items-start gap-3 px-4 py-3 text-left text-xs transition-colors duration-200 hover:bg-asquare-primary/5"
              >
                <span
                  aria-hidden
                  className={`mt-1 h-2 w-2 shrink-0 rounded-full ${TONE_DOT[timelineTone[task.timelineStatus]]}`}
                />
                <div className="min-w-0 flex-1">
                  <p className="font-semibold text-primary">{task.title}</p>
                  <p className="mt-1 flex flex-wrap items-center gap-2 text-[11px] text-muted">
                    <span className="inline-flex items-center gap-1">
                      <FiClock aria-hidden /> {formatTime(task.deadlineAt)}
                    </span>
                    <Badge tone={timelineTone[task.timelineStatus]}>
                      {task.timelineStatus}
                    </Badge>
                  </p>
                </div>
              </button>
            ))}
          </div>
        ))}
      </div>

      {openTask && (
        <TaskDetailPanel
          task={openTask}
          people={directory.people}
          nameOf={directory.nameOf}
          myEmployeeId={directory.myEmployeeId}
          onClose={() => setOpenId(null)}
          onChanged={() => setOpenId(null)}
        />
      )}
    </>
  );
}
