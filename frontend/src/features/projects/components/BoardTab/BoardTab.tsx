"use client";

import {
  DndContext,
  DragOverlay,
  PointerSensor,
  closestCorners,
  useSensor,
  useSensors,
  type DragEndEvent,
  type DragStartEvent,
} from "@dnd-kit/core";
import { SortableContext, arrayMove, horizontalListSortingStrategy } from "@dnd-kit/sortable";
import { useCallback, useMemo, useState } from "react";
import { Notice } from "@/shared/components/data-panels/Notice";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import type { TaskDetail } from "@/shared/lib/api";
import { useProjectBoard } from "../../hooks";
import { BoardColumn } from "./BoardColumn";
import { BoardTaskCard } from "./BoardTaskCard";
import { TaskDetailPanel } from "./TaskDetailPanel";

function BoardSkeleton() {
  return (
    <div className="flex gap-4 overflow-x-auto pb-2" aria-hidden>
      {Array.from({ length: 5 }).map((_, index) => (
        <div
          key={index}
          className="h-64 w-72 shrink-0 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
        />
      ))}
    </div>
  );
}

function AddColumnControl({ onAdd }: { onAdd: (name: string) => void }) {
  const [adding, setAdding] = useState(false);
  const [name, setName] = useState("");

  const submit = () => {
    const trimmed = name.trim();
    if (trimmed) onAdd(trimmed);
    setName("");
    setAdding(false);
  };

  if (!adding) {
    return (
      <button
        type="button"
        onClick={() => setAdding(true)}
        className="flex h-11 w-72 shrink-0 cursor-pointer items-center justify-center gap-1.5 rounded-xl border border-dashed border-asquare-border text-xs font-semibold text-muted transition-colors duration-200 hover:border-asquare-border-strong hover:bg-asquare-primary/5 hover:text-primary"
      >
        <span aria-hidden>+</span> Add column
      </button>
    );
  }

  return (
    <input
      autoFocus
      value={name}
      onChange={(event) => setName(event.target.value)}
      onBlur={submit}
      onKeyDown={(event) => {
        if (event.key === "Enter") {
          event.preventDefault();
          submit();
        }
        if (event.key === "Escape") {
          setName("");
          setAdding(false);
        }
      }}
      placeholder="Column name"
      className="h-11 w-72 shrink-0 rounded-xl border border-asquare-input bg-asquare-panel px-3 text-xs text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
    />
  );
}

export function BoardTab({ projectId, canManage }: { projectId: string; canManage: boolean }) {
  const {
    columns,
    loading,
    error,
    moveTask,
    createCard,
    addColumn,
    renameColumn,
    reorderColumns,
    deleteColumn,
    reload,
  } = useProjectBoard(projectId);
  const directory = useEmployeeDirectory();
  const [activeTaskId, setActiveTaskId] = useState<string | null>(null);
  const [activeColumnId, setActiveColumnId] = useState<string | null>(null);
  const [openTaskId, setOpenTaskId] = useState<string | null>(null);
  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 4 } }),
  );

  const findTask = useCallback(
    (taskId: string | null): TaskDetail | null =>
      taskId
        ? (columns?.flatMap((column) => column.tasks).find((t) => t.id === taskId) ?? null)
        : null,
    [columns],
  );
  const activeTask = useMemo(() => findTask(activeTaskId), [findTask, activeTaskId]);
  const openTask = useMemo(() => findTask(openTaskId), [findTask, openTaskId]);

  const isColumnDrag = (event: DragStartEvent | DragEndEvent) =>
    event.active.data.current?.type === "column";

  const onDragStart = (event: DragStartEvent) => {
    if (isColumnDrag(event)) {
      setActiveColumnId(String(event.active.id));
    } else {
      setActiveTaskId(String(event.active.id));
    }
  };

  const onDragEnd = (event: DragEndEvent) => {
    const wasColumnDrag = isColumnDrag(event);
    setActiveTaskId(null);
    setActiveColumnId(null);
    const { active, over } = event;
    if (!over || !columns) return;

    if (wasColumnDrag) {
      const activeId = String(active.id);
      const overId = String(over.id);
      if (activeId === overId) return;
      const oldIndex = columns.findIndex((column) => column.id === activeId);
      const overIndex = columns.findIndex((column) => column.id === overId);
      if (oldIndex === -1 || overIndex === -1) return;
      reorderColumns(arrayMove(columns, oldIndex, overIndex).map((column) => column.id));
      return;
    }

    const overId = String(over.id);
    const taskId = String(active.id);

    const overColumn = columns.find((column) => column.id === overId);
    if (overColumn) {
      moveTask(taskId, overColumn.id, overColumn.tasks.length);
      return;
    }

    const targetColumn = columns.find((column) =>
      column.tasks.some((task) => task.id === overId),
    );
    if (!targetColumn) return;
    const targetIndex = targetColumn.tasks.findIndex((task) => task.id === overId);
    moveTask(taskId, targetColumn.id, targetIndex);
  };

  if (loading) return <BoardSkeleton />;
  if (error) return <Notice tone="error">{error}</Notice>;
  if (!columns) return null;

  const activeColumn = activeColumnId ? columns.find((c) => c.id === activeColumnId) : null;

  return (
    <>
      {directory.failed && (
        <Notice tone="warning">
          The employee directory could not be loaded, so assignee names may be
          missing.
        </Notice>
      )}
      <DndContext
        sensors={sensors}
        collisionDetection={closestCorners}
        onDragStart={onDragStart}
        onDragEnd={onDragEnd}
      >
        <SortableContext
          items={columns.map((column) => column.id)}
          strategy={horizontalListSortingStrategy}
        >
          <div className="flex gap-4 overflow-x-auto pb-2">
            {columns.map((column) => (
              <BoardColumn
                key={column.id}
                column={column}
                nameOf={directory.nameOf}
                canManage={canManage}
                canDelete={column.tasks.length === 0 && columns.length > 1}
                onOpenTask={setOpenTaskId}
                onAddTask={(title) => createCard(column.id, title, directory.myEmployeeId)}
                onRenameColumn={(name) => renameColumn(column.id, name)}
                onDeleteColumn={() => deleteColumn(column.id)}
              />
            ))}
            {canManage && <AddColumnControl onAdd={addColumn} />}
          </div>
        </SortableContext>
        <DragOverlay>
          {activeTask ? (
            <BoardTaskCard task={activeTask} nameOf={directory.nameOf} onOpen={() => {}} />
          ) : activeColumn ? (
            <div className="h-64 w-72 rounded-xl border border-asquare-border-strong bg-asquare-muted/60 shadow-card" />
          ) : null}
        </DragOverlay>
      </DndContext>

      {openTask && (
        <TaskDetailPanel
          task={openTask}
          people={directory.people}
          nameOf={directory.nameOf}
          myEmployeeId={directory.myEmployeeId}
          onClose={() => setOpenTaskId(null)}
          onChanged={() => reload()}
        />
      )}
    </>
  );
}
