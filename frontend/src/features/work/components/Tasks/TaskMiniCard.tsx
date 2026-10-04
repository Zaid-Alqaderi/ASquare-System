"use client";

import { useState } from "react";
import { AvatarStack, Badge } from "@/shared/components/ui";
import type { TaskDetail } from "@/shared/lib/api";
import { deadlineSummary, liveAssignments, timelineTone } from "./tasks.utils";
import { TaskStatusBadgeRow } from "./TaskStatusBadgeRow";

/**
 * The inner body of a compact task card: title, status badges, an optional hover-expanded description, live
 * assignees and a timeline/deadline badge. Shared, presentational only (no click/drag wiring of its own) - used
 * by `features/projects/components/BoardTab/BoardTaskCard.tsx` (wraps it with `useSortable` drag attributes) and
 * `TasksBoardView.tsx` (wraps it with a plain click handler, read-only) so a task reads identically everywhere.
 */
export function TaskMiniCard({
  task,
  nameOf,
  expandOnHover = true,
}: {
  task: TaskDetail;
  nameOf: (employeeId: string | null | undefined) => string;
  /** False while a drag is in progress: a card that grows under the pointer moves every sortable rect below it. */
  expandOnHover?: boolean;
}) {
  const [hovered, setHovered] = useState(false);
  const expanded = expandOnHover && hovered;
  const deadline = deadlineSummary(task);
  const assignees = liveAssignments(task).map((assignment) => ({
    employeeId: assignment.assigneeEmployeeId,
    name: nameOf(assignment.assigneeEmployeeId),
  }));

  return (
    <div
      onMouseEnter={() => setHovered(true)}
      onMouseLeave={() => setHovered(false)}
      className="min-w-0 space-y-2"
    >
      <p className="break-words font-semibold text-primary [overflow-wrap:anywhere]">{task.title}</p>
      <TaskStatusBadgeRow task={task} />
      {expanded && task.description && (
        <p className="line-clamp-3 text-[11px] text-muted">{task.description}</p>
      )}
      <div className="flex items-center justify-between gap-2">
        <AvatarStack people={assignees} max={3} />
        <div className="min-w-0 overflow-hidden text-ellipsis">
          <Badge tone={timelineTone[task.timelineStatus]}>{deadline.text}</Badge>
        </div>
      </div>
    </div>
  );
}
