"use client";

import { useDndContext } from "@dnd-kit/core";
import { useSortable } from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import type { TaskDetail } from "@/shared/lib/api";
import { TaskMiniCard } from "@/features/work/components/Tasks/TaskMiniCard";
import { isPendingTaskId } from "../../utils/board-dnd.utils";

const surfaceClass =
  "rounded-xl border border-asquare-border bg-asquare-panel p-3 text-xs shadow-card";

/** The card's look without any drag wiring - rendered inside the `DragOverlay`, which must not register a second
 * sortable under the same id as the card being dragged. */
export function BoardTaskCardSurface({
  task,
  nameOf,
}: {
  task: TaskDetail;
  nameOf: (employeeId: string | null | undefined) => string;
}) {
  return (
    <div className={`${surfaceClass} cursor-grabbing border-asquare-border-strong shadow-lg`}>
      <TaskMiniCard task={task} nameOf={nameOf} expandOnHover={false} />
    </div>
  );
}

/**
 * One card on the board. This is a real `TaskManagement.Tasks` row (`TaskDetail`), not a project-local copy; its
 * body (`TaskMiniCard`) is the same shared status/priority/timeline/avatar rendering the global Tasks feature's
 * Board view uses, so a task reads identically everywhere. A real click (not a drag) opens the shared task detail
 * panel via `onOpen`. This component only adds the drag affordance on top.
 */
export function BoardTaskCard({
  task,
  nameOf,
  onOpen,
}: {
  task: TaskDetail;
  nameOf: (employeeId: string | null | undefined) => string;
  onOpen: () => void;
}) {
  const pending = isPendingTaskId(task.id);
  const { active } = useDndContext();
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } =
    useSortable({ id: task.id, data: { type: "card" }, disabled: pending });

  return (
    <div
      ref={setNodeRef}
      style={{ transform: CSS.Translate.toString(transform), transition }}
      {...attributes}
      {...listeners}
      onClick={pending ? undefined : onOpen}
      className={`${surfaceClass} shrink-0 transition-colors duration-200 hover:border-asquare-border-strong ${
        pending ? "cursor-progress opacity-60" : "cursor-grab active:cursor-grabbing"
      } ${isDragging ? "opacity-40" : ""}`}
    >
      <TaskMiniCard task={task} nameOf={nameOf} expandOnHover={!active} />
    </div>
  );
}
