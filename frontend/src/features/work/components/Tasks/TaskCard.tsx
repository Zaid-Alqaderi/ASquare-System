import { useState, type ReactNode } from "react";
import { Avatar, ProfileAvatarLink } from "@/shared/components/ui";
import type { TaskDetail } from "@/shared/lib/api";
import {
  formatInstant,
  humanize,
} from "@/shared/components/data-panels/format";
import { deadlineSummary, liveAssignments, workflowDot } from "./tasks.utils";

const MAX_AVATARS = 3;

function ClockIcon() {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      className="h-3.5 w-3.5 shrink-0"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      <circle cx="12" cy="12" r="9" />
      <path d="M12 7v5l3 2" />
    </svg>
  );
}

function ChevronIcon({ open }: { open: boolean }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      className={`h-4 w-4 shrink-0 transition-transform duration-200 ${open ? "rotate-180" : ""}`}
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      <path d="m6 9 6 6 6-6" />
    </svg>
  );
}

function FlagIcon() {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      className="h-3.5 w-3.5 shrink-0"
      fill="currentColor"
    >
      <path d="M5 3a1 1 0 0 1 1 1v1h11.4a1 1 0 0 1 .8 1.6L16.5 9l1.7 2.4a1 1 0 0 1-.8 1.6H6v7a1 1 0 1 1-2 0V4a1 1 0 0 1 1-1Z" />
    </svg>
  );
}

/** Only the priorities that call for attention get a marker on the card; the full value is in the detail view. */
const PRIORITY_MARK = {
  Urgent: "text-asquare-destructive",
  High: "text-asquare-warning",
} as const;

/** One task as a full-width row. The chevron expands `children` (the details) in place. */
export function TaskCard({
  task,
  nameOf,
  expanded,
  onToggle,
  children,
}: {
  task: TaskDetail;
  nameOf: (employeeId: string | null | undefined) => string;
  expanded: boolean;
  onToggle: () => void;
  children: ReactNode;
}) {
  // Mount the details on first expand, then keep them so the collapse can animate.
  const [everExpanded, setEverExpanded] = useState(expanded);
  if (expanded && !everExpanded) setEverExpanded(true);
  const panelId = `task-panel-${task.id}`;
  const assignments = liveAssignments(task);
  const done = assignments.filter((a) => a.status === "Completed").length;
  const progress = assignments.length
    ? Math.round((done / assignments.length) * 100)
    : 0;
  const deadline = deadlineSummary(task);
  const mark =
    task.priority === "Urgent" || task.priority === "High"
      ? task.priority
      : null;
  const visible = assignments.slice(0, MAX_AVATARS);
  const extra = assignments.length - visible.length;

  return (
    <div
      className={`rounded-xl border bg-asquare-panel shadow-card transition-colors duration-200 hover:border-asquare-border-strong ${
        deadline.urgent
          ? "border-asquare-destructive/50"
          : "border-asquare-border"
      } ${task.archivedAt ? "opacity-70" : ""}`}
    >
      <button
        type="button"
        onClick={onToggle}
        aria-expanded={expanded}
        aria-controls={panelId}
        className="group flex w-full cursor-pointer flex-col gap-3 rounded-xl px-4 py-3 text-left focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary md:flex-row md:items-center md:gap-6"
      >
        <div className="flex min-w-0 flex-1 flex-col">
          <div className="flex items-center gap-3 text-[11px] font-semibold">
            <span className="flex items-center gap-1.5 text-muted">
              <span
                aria-hidden
                className={`h-2 w-2 rounded-full ${workflowDot[task.workflowStatus]}`}
              />
              {humanize(task.workflowStatus)}
              {task.archivedAt && " - archived"}
            </span>
            {mark && (
              <span
                className={`flex items-center gap-1 ${PRIORITY_MARK[mark]}`}
              >
                <FlagIcon />
                {mark}
              </span>
            )}
          </div>
          <h3 className="mt-1.5 truncate font-semibold text-primary">
            {task.title}
          </h3>
          {task.description && (
            <p className="mt-0.5 line-clamp-1 text-xs text-muted">
              {task.description}
            </p>
          )}
        </div>

        {assignments.length > 0 && (
          <div className="md:w-40 md:shrink-0">
            <div
              className="h-1 overflow-hidden rounded-full bg-asquare-muted"
              role="progressbar"
              aria-label="Assignments completed"
              aria-valuemin={0}
              aria-valuemax={assignments.length}
              aria-valuenow={done}
            >
              <div
                className="h-full rounded-full bg-asquare-success transition-[width] duration-300"
                style={{ width: `${progress}%` }}
              />
            </div>
            <p className="mt-1 text-[11px] text-subtle">
              {done} of {assignments.length} done
            </p>
          </div>
        )}

        <div className="flex items-center justify-between gap-6 md:shrink-0 md:justify-end">
          <div className="flex min-w-0 items-center md:w-48">
            <div className="flex -space-x-2">
              {visible.map((assignment) => (
                <ProfileAvatarLink
                  key={assignment.id}
                  employeeId={assignment.assigneeEmployeeId}
                  stopPropagation
                  className="rounded-full ring-2 ring-[var(--asquare-panel)]"
                >
                  <Avatar
                    name={nameOf(assignment.assigneeEmployeeId)}
                    employeeId={assignment.assigneeEmployeeId}
                  />
                </ProfileAvatarLink>
              ))}
              {extra > 0 && (
                <span className="flex h-8 w-8 items-center justify-center rounded-full bg-asquare-muted text-[11px] font-bold text-muted ring-2 ring-[var(--asquare-panel)]">
                  +{extra}
                </span>
              )}
            </div>
            {assignments.length === 1 && (
              <span className="ml-2 truncate text-xs text-muted">
                {nameOf(assignments[0].assigneeEmployeeId)}
              </span>
            )}
          </div>
          <span
            title={formatInstant(task.deadlineAt, task.timeZoneId)}
            className={`flex shrink-0 items-center gap-1 text-xs font-medium md:w-32 md:justify-end ${
              deadline.urgent ? "text-asquare-destructive" : "text-muted"
            }`}
          >
            <ClockIcon />
            {deadline.text}
          </span>
          <span className="text-muted group-hover:text-primary">
            <ChevronIcon open={expanded} />
          </span>
        </div>
      </button>

      <div
        id={panelId}
        role="region"
        aria-label={`${task.title} details`}
        className={`grid transition-[grid-template-rows,visibility] duration-200 ${
          expanded ? "grid-rows-[1fr]" : "invisible grid-rows-[0fr]"
        }`}
      >
        <div className="min-h-0 overflow-hidden">
          {everExpanded && (
            <div className="border-t border-asquare-border px-4 py-4">
              {children}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}

export function TaskCardSkeleton() {
  return (
    <div
      aria-hidden
      className="flex h-[4.5rem] items-center justify-between gap-6 rounded-xl border border-asquare-border bg-asquare-panel px-4 py-3 shadow-card motion-safe:animate-pulse"
    >
      <div className="flex-1 space-y-2">
        <div className="h-3 w-24 rounded bg-asquare-muted" />
        <div className="h-4 w-1/2 rounded bg-asquare-muted" />
      </div>
      <div className="h-8 w-16 rounded-full bg-asquare-muted" />
      <div className="h-3 w-24 rounded bg-asquare-muted" />
    </div>
  );
}
