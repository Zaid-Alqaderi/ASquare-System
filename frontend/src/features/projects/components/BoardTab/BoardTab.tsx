"use client";

import {
  DndContext,
  DragOverlay,
  KeyboardSensor,
  PointerSensor,
  closestCenter,
  pointerWithin,
  rectIntersection,
  useSensor,
  useSensors,
  type Collision,
  type CollisionDetection,
  type DragEndEvent,
  type DragOverEvent,
  type DragStartEvent,
  type UniqueIdentifier,
} from "@dnd-kit/core";
import {
  SortableContext,
  arrayMove,
  horizontalListSortingStrategy,
  sortableKeyboardCoordinates,
} from "@dnd-kit/sortable";
import { useCallback, useMemo, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { Notice } from "@/shared/components/data-panels/Notice";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import type { TaskDetail } from "@/shared/lib/api";
import { useProjectBoard, useProjectMembers } from "../../hooks";
import type { BoardColumnView } from "../../hooks/useProjectBoard";
import {
  columnBodyId,
  findContainer,
  moveCardBetweenColumns,
  resolveDrop,
  settleDrop,
} from "../../utils/board-dnd.utils";
import { BoardColumn, BoardColumnPreview } from "./BoardColumn";
import { BoardTaskCardSurface } from "./BoardTaskCard";
import { BoardTaskCreateModal } from "./BoardTaskCreateModal";
import { TaskDetailPanel } from "./TaskDetailPanel";

// Bounded to the viewport below the sticky project header and tab bar, so columns share one height and scroll
// internally instead of stretching the page to the longest column.
const BOARD_HEIGHT = "h-[calc(100dvh-18rem)] min-h-[26rem]";

type DragType = "card" | "column" | "column-body";

const dragTypeOf = (data: { current?: Record<string, unknown> | null } | undefined) =>
  data?.current?.type as DragType | undefined;

function BoardSkeleton() {
  return (
    <div className={`flex gap-4 overflow-x-hidden pb-4 ${BOARD_HEIGHT}`} aria-hidden>
      {Array.from({ length: 5 }).map((_, index) => (
        <div
          key={index}
          className="h-full w-72 shrink-0 animate-pulse rounded-xl border border-asquare-border bg-asquare-muted/40"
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
        className="flex h-11 w-72 shrink-0 cursor-pointer items-center justify-center gap-1.5 self-start rounded-xl border border-dashed border-asquare-border text-xs font-semibold text-muted transition-colors duration-200 hover:border-asquare-border-strong hover:bg-asquare-primary/5 hover:text-primary"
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
      className="h-11 w-72 shrink-0 self-start rounded-xl border border-asquare-input bg-asquare-panel px-3 text-xs text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary"
    />
  );
}

export function BoardTab({ projectId, canManage }: { projectId: string; canManage: boolean }) {
  const {
    columns,
    loading,
    refreshing,
    error,
    replaceTask,
    moveTask,
    createCard,
    addColumn,
    renameColumn,
    reorderColumns,
    deleteColumn,
  } = useProjectBoard(projectId);
  const directory = useEmployeeDirectory();
  const { items: projectMembers } = useProjectMembers(projectId);
  // Assignees offered on this board are scoped to this project's membership, not every employee in the
  // company directory - someone outside the project shouldn't show up as an assignable person here.
  const projectPeople = useMemo(() => {
    const memberIds = new Set(projectMembers.map((member) => member.employeeId));
    return directory.people.filter((person) => memberIds.has(person.employeeId));
  }, [directory.people, projectMembers]);
  const [activeTaskId, setActiveTaskId] = useState<string | null>(null);
  const [activeColumnId, setActiveColumnId] = useState<string | null>(null);
  // While a card is dragged, the board renders this preview so the card visibly moves between columns; the real
  // `columns` only change once, on drop, through `moveTask`.
  const [dragColumns, setDragColumns] = useState<BoardColumnView[] | null>(null);
  const [openTaskId, setOpenTaskId] = useState<string | null>(null);
  const [addingToColumnId, setAddingToColumnId] = useState<string | null>(null);
  const lastOverId = useRef<UniqueIdentifier | null>(null);
  const suppressClick = useRef(false);

  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 4 } }),
    useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }),
  );

  const rendered = dragColumns ?? columns;
  const renderedRef = useRef(rendered);
  renderedRef.current = rendered;

  const findTask = useCallback(
    (taskId: string | null): TaskDetail | null =>
      taskId
        ? (columns?.flatMap((column) => column.tasks).find((t) => t.id === taskId) ?? null)
        : null,
    [columns],
  );
  const activeTask = useMemo(() => findTask(activeTaskId), [findTask, activeTaskId]);
  const openTask = useMemo(() => findTask(openTaskId), [findTask, openTaskId]);

  /** Columns only collide with columns. Cards collide with cards and column bodies (a body hit resolves to the
   * nearest card in it, so gaps between cards don't snap to the end), and a column header maps to its body. */
  const collisionDetection: CollisionDetection = useCallback((args) => {
    const typeOf = (id: UniqueIdentifier) =>
      dragTypeOf(args.droppableContainers.find((container) => container.id === id)?.data);

    if (dragTypeOf(args.active.data) === "column") {
      return closestCenter({
        ...args,
        droppableContainers: args.droppableContainers.filter((c) => dragTypeOf(c.data) === "column"),
      });
    }

    const board = renderedRef.current ?? [];
    const targets = args.droppableContainers.filter((c) => dragTypeOf(c.data) !== "column");
    const pointerHits = pointerWithin({ ...args, droppableContainers: targets });
    const hits = pointerHits.length > 0 ? pointerHits : rectIntersection({ ...args, droppableContainers: targets });

    let result: Collision[] = [];
    const cardHit = hits.find((hit) => typeOf(hit.id) === "card");
    const bodyHit = hits.find((hit) => typeOf(hit.id) === "column-body");
    if (cardHit) {
      result = [cardHit];
    } else if (bodyHit) {
      const columnId = findContainer(board, String(bodyHit.id));
      const cardIds = new Set(board.find((c) => c.id === columnId)?.tasks.map((t) => t.id) ?? []);
      const cardsInColumn = targets.filter((c) => cardIds.has(String(c.id)));
      const nearest =
        cardsInColumn.length > 0 ? closestCenter({ ...args, droppableContainers: cardsInColumn }) : [];
      result = nearest.length > 0 ? [nearest[0]] : [bodyHit];
    } else {
      const header = pointerWithin({
        ...args,
        droppableContainers: args.droppableContainers.filter((c) => dragTypeOf(c.data) === "column"),
      })[0];
      if (header) result = [{ id: columnBodyId(String(header.id)) }];
    }

    if (result.length > 0) lastOverId.current = result[0].id;
    else if (lastOverId.current) result = [{ id: lastOverId.current }];
    return result;
  }, []);

  const endDrag = () => {
    setActiveTaskId(null);
    setActiveColumnId(null);
    setDragColumns(null);
    lastOverId.current = null;
    // A pointer release over the card can still dispatch a click; don't let it open the task panel.
    suppressClick.current = true;
    window.setTimeout(() => {
      suppressClick.current = false;
    }, 0);
  };

  const onDragStart = ({ active }: DragStartEvent) => {
    lastOverId.current = null;
    if (dragTypeOf(active.data) === "column") {
      setActiveColumnId(String(active.id));
    } else {
      setActiveTaskId(String(active.id));
      setDragColumns(columns);
    }
  };

  const onDragOver = ({ active, over }: DragOverEvent) => {
    if (!over || dragTypeOf(active.data) === "column") return;
    const activeId = String(active.id);
    const overId = String(over.id);
    if (activeId === overId) return;
    const translated = active.rect.current.translated;
    const placeBelow = translated != null && translated.top > over.rect.top + over.rect.height / 2;
    setDragColumns((current) =>
      current ? moveCardBetweenColumns(current, activeId, overId, placeBelow) : current,
    );
  };

  const onDragEnd = ({ active, over }: DragEndEvent) => {
    const wasColumnDrag = dragTypeOf(active.data) === "column";
    const preview = dragColumns;
    endDrag();
    if (!over || !columns) return;

    const activeId = String(active.id);
    const overId = String(over.id);

    if (wasColumnDrag) {
      if (activeId === overId) return;
      const oldIndex = columns.findIndex((column) => column.id === activeId);
      const overIndex = columns.findIndex((column) => column.id === overId);
      if (oldIndex === -1 || overIndex === -1) return;
      reorderColumns(arrayMove(columns, oldIndex, overIndex).map((column) => column.id));
      return;
    }

    if (!preview) return;
    const target = resolveDrop(columns, settleDrop(preview, activeId, overId), activeId);
    if (target) moveTask(activeId, target.columnId, target.index);
  };

  const openTaskPanel = (taskId: string) => {
    if (!suppressClick.current) setOpenTaskId(taskId);
  };

  if (loading && !columns) return <BoardSkeleton />;
  if (error && !columns) return <Notice tone="error">{error}</Notice>;
  if (!columns || !rendered) return null;

  const activeColumn = activeColumnId ? columns.find((c) => c.id === activeColumnId) : null;

  const overlay = (
    <DragOverlay>
      {activeTask ? (
        <BoardTaskCardSurface task={activeTask} nameOf={directory.nameOf} />
      ) : activeColumn ? (
        <BoardColumnPreview column={activeColumn} nameOf={directory.nameOf} />
      ) : null}
    </DragOverlay>
  );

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
        collisionDetection={collisionDetection}
        onDragStart={onDragStart}
        onDragOver={onDragOver}
        onDragEnd={onDragEnd}
        onDragCancel={endDrag}
      >
        <SortableContext
          items={rendered.map((column) => column.id)}
          strategy={horizontalListSortingStrategy}
        >
          <div
            aria-busy={refreshing}
            className={`flex items-stretch gap-4 overflow-x-auto pb-4 transition-opacity duration-200 ${BOARD_HEIGHT} ${
              refreshing ? "opacity-70" : ""
            }`}
          >
            {rendered.map((column) => (
              <BoardColumn
                key={column.id}
                column={column}
                nameOf={directory.nameOf}
                canManage={canManage}
                canDelete={column.tasks.length === 0 && rendered.length > 1}
                onOpenTask={openTaskPanel}
                onAddTask={() => setAddingToColumnId(column.id)}
                onRenameColumn={(name) => renameColumn(column.id, name)}
                onDeleteColumn={() => deleteColumn(column.id)}
              />
            ))}
            {canManage && <AddColumnControl onAdd={addColumn} />}
          </div>
        </SortableContext>
        {typeof document === "undefined" ? overlay : createPortal(overlay, document.body)}
      </DndContext>

      {openTask && (
        <TaskDetailPanel
          task={openTask}
          people={projectPeople}
          nameOf={directory.nameOf}
          myEmployeeId={directory.myEmployeeId}
          onClose={() => setOpenTaskId(null)}
          onChanged={replaceTask}
        />
      )}

      {addingToColumnId && (
        <BoardTaskCreateModal
          columnName={rendered.find((column) => column.id === addingToColumnId)?.name ?? ""}
          people={projectPeople}
          myEmployeeId={directory.myEmployeeId}
          onClose={() => setAddingToColumnId(null)}
          onCreate={(input) => createCard(addingToColumnId, input)}
        />
      )}
    </>
  );
}
