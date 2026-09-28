"use client";

import type { TaskDetail } from "@/shared/lib/api";
import type { TaskGroupKey } from "./tasks.utils";
import { TaskMiniCard } from "./TaskMiniCard";

/**
 * A read-only, spatial view of the same four groups the list view already renders as stacked sections
 * (pending/active/completed/closed), side by side instead - the same page of fetched tasks, no new fetch
 * strategy. There is no drag-to-change-status here: workflow status is derived server-side
 * (TaskDerivedStatus.CalculateWorkflow), never directly settable by the client, so a card can only be opened
 * (via `onOpen`, which the caller wires to the same `TaskDetailPanel` the list view uses) - status changes happen
 * through that panel's own accept/start/complete actions, not by dragging a card between columns.
 */
export function TasksBoardView({
  groups,
  nameOf,
  onOpen,
}: {
  groups: { key: TaskGroupKey; title: string; tasks: TaskDetail[] }[];
  nameOf: (employeeId: string | null | undefined) => string;
  onOpen: (taskId: string) => void;
}) {
  return (
    <div className="flex gap-4 overflow-x-auto pb-2">
      {groups.map((group) => (
        <div
          key={group.key}
          className="flex w-72 shrink-0 flex-col rounded-xl border border-asquare-border bg-asquare-muted/30"
        >
          <div className="flex items-center justify-between px-3 py-3">
            <h3 className="truncate text-sm font-semibold text-primary">{group.title}</h3>
            <span className="shrink-0 rounded-full bg-asquare-panel px-2 py-0.5 text-[11px] font-semibold text-muted">
              {group.tasks.length}
            </span>
          </div>
          <div className="min-h-24 flex-1 space-y-2 overflow-y-auto px-3 pb-3">
            {group.tasks.length === 0 ? (
              <p className="rounded-lg border border-dashed border-asquare-border px-3 py-6 text-center text-[11px] text-subtle">
                Nothing here.
              </p>
            ) : (
              group.tasks.map((task) => (
                <button
                  key={task.id}
                  type="button"
                  onClick={() => onOpen(task.id)}
                  className="w-full cursor-pointer rounded-xl border border-asquare-border bg-asquare-panel p-3 text-left text-xs shadow-card transition-colors duration-200 hover:border-asquare-border-strong"
                >
                  <TaskMiniCard task={task} nameOf={nameOf} />
                </button>
              ))
            )}
          </div>
        </div>
      ))}
    </div>
  );
}
