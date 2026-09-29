/**
 * Pure helpers behind the project board's drag-and-drop. Columns are both sortable items (for column reordering)
 * and card containers, so a column's card area is registered under its own droppable id (`columnBodyId`) - dnd-kit
 * keys droppables by id, and reusing the column id for both would make one registration overwrite the other.
 */

export interface DndColumn<T extends { id: string }> {
  id: string;
  tasks: T[];
}

export interface DropTarget {
  columnId: string;
  /** Where the card lands among the target column's OTHER cards (0 = first), as `moveTask` expects. */
  index: number;
}

const BODY_PREFIX = "column-body:";
const PENDING_PREFIX = "pending-";

export const columnBodyId = (columnId: string) => `${BODY_PREFIX}${columnId}`;

export const isColumnBodyId = (id: string) => id.startsWith(BODY_PREFIX);

export const isPendingTaskId = (id: string) => id.startsWith(PENDING_PREFIX);

/** Maps a card id, a column id or a column-body id to the id of the column that contains it. */
export function findContainer<T extends { id: string }>(
  columns: DndColumn<T>[],
  id: string,
): string | null {
  if (isColumnBodyId(id)) {
    const columnId = id.slice(BODY_PREFIX.length);
    return columns.some((column) => column.id === columnId) ? columnId : null;
  }
  if (columns.some((column) => column.id === id)) return id;
  return columns.find((column) => column.tasks.some((task) => task.id === id))?.id ?? null;
}

/**
 * Drag-over preview: moves the active card into the column under the pointer. Same-column reordering is left to
 * the sortable strategy's transforms (and settled by `settleDrop`), so this only changes state when the card
 * crosses into another column. Returns the input array unchanged when nothing moves.
 */
export function moveCardBetweenColumns<C extends DndColumn<{ id: string }>>(
  columns: C[],
  activeId: string,
  overId: string,
  placeBelow: boolean,
): C[] {
  const fromId = findContainer(columns, activeId);
  const toId = findContainer(columns, overId);
  if (!fromId || !toId || fromId === toId) return columns;

  const source = columns.find((column) => column.id === fromId)!;
  const target = columns.find((column) => column.id === toId)!;
  const task = source.tasks.find((t) => t.id === activeId);
  if (!task) return columns;

  const overIndex = target.tasks.findIndex((t) => t.id === overId);
  const index =
    overIndex === -1 ? target.tasks.length : overIndex + (placeBelow ? 1 : 0);

  return columns.map((column) => {
    if (column.id === fromId) {
      return { ...column, tasks: column.tasks.filter((t) => t.id !== activeId) };
    }
    if (column.id === toId) {
      const tasks = [...column.tasks];
      tasks.splice(Math.min(index, tasks.length), 0, task);
      return { ...column, tasks };
    }
    return column;
  });
}

/** Drop: applies the final same-column reorder (active card takes the over card's slot, as `arrayMove` does). */
export function settleDrop<C extends DndColumn<{ id: string }>>(
  columns: C[],
  activeId: string,
  overId: string | null,
): C[] {
  if (!overId || overId === activeId) return columns;
  const columnId = findContainer(columns, activeId);
  if (!columnId || findContainer(columns, overId) !== columnId) return columns;

  return columns.map((column) => {
    if (column.id !== columnId) return column;
    const from = column.tasks.findIndex((t) => t.id === activeId);
    const to = column.tasks.findIndex((t) => t.id === overId);
    if (from === -1 || to === -1 || from === to) return column;
    const tasks = [...column.tasks];
    const [moved] = tasks.splice(from, 1);
    tasks.splice(to, 0, moved);
    return { ...column, tasks };
  });
}

/** Compares where the card started with where it ended; `null` when the drop changed nothing. */
export function resolveDrop<T extends { id: string }>(
  original: DndColumn<T>[],
  final: DndColumn<T>[],
  activeId: string,
): DropTarget | null {
  const locate = (columns: DndColumn<T>[]) => {
    for (const column of columns) {
      const index = column.tasks.findIndex((task) => task.id === activeId);
      if (index !== -1) return { columnId: column.id, index };
    }
    return null;
  };
  const before = locate(original);
  const after = locate(final);
  if (!before || !after) return null;
  if (before.columnId === after.columnId && before.index === after.index) return null;
  return after;
}
