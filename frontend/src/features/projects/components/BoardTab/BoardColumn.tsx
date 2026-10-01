"use client";

import { useDroppable } from "@dnd-kit/core";
import { SortableContext, useSortable, verticalListSortingStrategy } from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import { useState } from "react";
import { FiMenu, FiTrash2 } from "react-icons/fi";
import type { BoardColumnView } from "../../hooks/useProjectBoard";
import { columnBodyId } from "../../utils/board-dnd.utils";
import { BoardTaskCard, BoardTaskCardSurface } from "./BoardTaskCard";

const PREVIEW_CARD_COUNT = 4;

/** What the `DragOverlay` shows while a column is dragged: its header and first few cards, with no drag wiring.
 * The overlay is sized to the source column's rect, so this fills it rather than setting its own height. */
export function BoardColumnPreview({
  column,
  nameOf,
}: {
  column: BoardColumnView;
  nameOf: (employeeId: string | null | undefined) => string;
}) {
  return (
    <div className="flex h-full w-full cursor-grabbing flex-col overflow-hidden rounded-xl border border-asquare-border-strong bg-asquare-muted/60 shadow-lg backdrop-blur-sm">
      <div className="flex items-center gap-2 px-3 py-3">
        <FiMenu aria-hidden className="shrink-0 text-subtle" />
        <h3 className="min-w-0 flex-1 truncate text-sm font-semibold text-primary">{column.name}</h3>
        <span className="shrink-0 rounded-full bg-asquare-panel px-2 py-0.5 text-[11px] font-semibold text-muted">
          {column.tasks.length}
        </span>
      </div>
      <div className="flex min-h-0 flex-1 flex-col gap-2 overflow-hidden px-3 pb-3">
        {column.tasks.slice(0, PREVIEW_CARD_COUNT).map((task) => (
          <BoardTaskCardSurface key={task.id} task={task} nameOf={nameOf} />
        ))}
      </div>
    </div>
  );
}

export function BoardColumn({
  column,
  nameOf,
  canManage,
  canDelete,
  onOpenTask,
  onAddTask,
  onRenameColumn,
  onDeleteColumn,
}: {
  column: BoardColumnView;
  nameOf: (employeeId: string | null | undefined) => string;
  /** Whether the caller can rename/delete this column and drag it to reorder (Manager or CEO/Administration). */
  canManage: boolean;
  /** False when this column still has cards, or is the board's last remaining column - the server enforces both,
   * this is just an upfront UX signal (disabled button + tooltip) so a doomed request isn't even attempted. */
  canDelete: boolean;
  onOpenTask: (taskId: string) => void;
  onAddTask: (title: string) => void;
  onRenameColumn: (name: string) => void;
  onDeleteColumn: () => void;
}) {
  const { setNodeRef: setDropRef, isOver } = useDroppable({
    id: columnBodyId(column.id),
    data: { type: "column-body", columnId: column.id },
  });
  const {
    attributes,
    listeners,
    setNodeRef: setSortableRef,
    transform,
    transition,
    isDragging,
  } = useSortable({ id: column.id, data: { type: "column" } });
  const [adding, setAdding] = useState(false);
  const [title, setTitle] = useState("");
  const [renaming, setRenaming] = useState(false);
  const [nameDraft, setNameDraft] = useState(column.name);

  const submitTask = () => {
    const trimmed = title.trim();
    if (trimmed) onAddTask(trimmed);
    setTitle("");
    setAdding(false);
  };

  const startRenaming = () => {
    if (!canManage) return;
    setNameDraft(column.name);
    setRenaming(true);
  };

  const commitRename = () => {
    const trimmed = nameDraft.trim();
    if (trimmed && trimmed !== column.name) onRenameColumn(trimmed);
    setRenaming(false);
  };

  return (
    <div
      ref={setSortableRef}
      style={{ transform: CSS.Translate.toString(transform), transition }}
      className={`flex h-full min-h-0 w-72 shrink-0 flex-col rounded-xl border border-asquare-border bg-asquare-muted/30 ${
        isDragging ? "opacity-40" : ""
      }`}
    >
      <div className="flex items-center gap-2 px-3 py-3">
        {canManage && (
          <button
            type="button"
            aria-label="Drag to reorder column"
            className="shrink-0 cursor-grab touch-none rounded p-0.5 text-subtle hover:text-primary active:cursor-grabbing"
            {...attributes}
            {...listeners}
          >
            <FiMenu aria-hidden />
          </button>
        )}
        {renaming ? (
          <input
            autoFocus
            value={nameDraft}
            onChange={(event) => setNameDraft(event.target.value)}
            onBlur={commitRename}
            onKeyDown={(event) => {
              if (event.key === "Enter") {
                event.preventDefault();
                commitRename();
              }
              if (event.key === "Escape") {
                setNameDraft(column.name);
                setRenaming(false);
              }
            }}
            className="min-w-0 flex-1 rounded-lg border border-asquare-input bg-asquare-panel px-1.5 py-0.5 text-sm font-semibold text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
          />
        ) : (
          <h3
            className={`min-w-0 flex-1 truncate text-sm font-semibold text-primary ${
              canManage ? "cursor-text rounded px-1 -mx-1 hover:bg-asquare-primary/10" : ""
            }`}
            onClick={startRenaming}
            title={canManage ? "Click to rename" : undefined}
          >
            {column.name}
          </h3>
        )}
        <span className="shrink-0 rounded-full bg-asquare-panel px-2 py-0.5 text-[11px] font-semibold text-muted">
          {column.tasks.length}
        </span>
        {canManage && (
          <button
            type="button"
            disabled={!canDelete}
            onClick={onDeleteColumn}
            title={
              canDelete
                ? "Delete column"
                : column.tasks.length > 0
                  ? "Move or archive this column's tasks before deleting it"
                  : "A board must keep at least one column"
            }
            className="shrink-0 cursor-pointer rounded p-0.5 text-subtle transition-colors duration-200 hover:text-asquare-destructive disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:text-subtle"
          >
            <FiTrash2 aria-hidden />
          </button>
        )}
      </div>

      <div
        ref={setDropRef}
        className={`mx-1 flex min-h-24 flex-1 flex-col gap-2 overflow-y-auto overflow-x-hidden rounded-lg px-2 pb-2 transition-colors duration-150 ${
          isOver ? "bg-asquare-primary/5" : ""
        }`}
      >
        <SortableContext
          items={column.tasks.map((task) => task.id)}
          strategy={verticalListSortingStrategy}
        >
          {column.tasks.length === 0 ? (
            <p className="flex flex-1 items-center justify-center rounded-lg border border-dashed border-asquare-border px-3 py-6 text-center text-[11px] text-subtle">
              No tasks here yet.
            </p>
          ) : (
            column.tasks.map((task) => (
              <BoardTaskCard
                key={task.id}
                task={task}
                nameOf={nameOf}
                onOpen={() => onOpenTask(task.id)}
              />
            ))
          )}
        </SortableContext>
      </div>

      {canManage ? <div className="p-3 pt-1">
        {adding ? (
          <input
            autoFocus
            value={title}
            onChange={(event) => setTitle(event.target.value)}
            onBlur={submitTask}
            onKeyDown={(event) => {
              if (event.key === "Enter") {
                event.preventDefault();
                submitTask();
              }
              if (event.key === "Escape") {
                setTitle("");
                setAdding(false);
              }
            }}
            placeholder="Task title"
            className="w-full rounded-lg border border-asquare-input bg-asquare-panel px-2.5 py-1.5 text-xs text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
          />
        ) : (
          <button
            type="button"
            onClick={() => setAdding(true)}
            className="flex w-full cursor-pointer items-center gap-1.5 rounded-lg px-2.5 py-1.5 text-xs font-semibold text-muted transition-colors duration-200 hover:bg-asquare-primary/10 hover:text-primary"
          >
            <span aria-hidden>+</span> Add task
          </button>
        )}
      </div> : null}
    </div>
  );
}
