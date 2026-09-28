"use client";

import { useSortable } from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import type { TaskDetail } from "@/shared/lib/api";
import { TaskMiniCard } from "@/features/work/components/Tasks/TaskMiniCard";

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
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } =
    useSortable({ id: task.id, data: { type: "card" } });

  return (
    <div
      ref={setNodeRef}
      style={{ transform: CSS.Translate.toString(transform), transition }}
      {...attributes}
      {...listeners}
      onClick={onOpen}
      className={`cursor-grab rounded-xl border border-asquare-border bg-asquare-panel p-3 text-xs shadow-card transition-colors duration-200 hover:border-asquare-border-strong active:cursor-grabbing ${
        isDragging ? "opacity-40" : ""
      }`}
    >
      <TaskMiniCard task={task} nameOf={nameOf} />
    </div>
  );
}
