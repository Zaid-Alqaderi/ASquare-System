"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { api, collectPages, describeApiError } from "@/shared/lib/api";
import type { ProjectBoardColumnSummary, TaskDetail } from "@/shared/lib/api";
import { useToast } from "@/shared/providers";
import { isPendingTaskId } from "../utils/board-dnd.utils";
import { computeDropPosition, positionAfter } from "../utils/position.utils";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

// The tasks endpoint caps pageSize at 100 (like every other list endpoint) - a board's full card set is collected
// with a paging loop instead of one oversized request. 20 pages (2,000 cards) is a generous ceiling for a single
// project's complete task history; truncation past that is reported, not silently dropped.
const TASK_PAGE_SIZE = 100;
const TASK_MAX_PAGES = 20;

export interface BoardColumnView {
  id: string;
  name: string;
  order: number;
  rowVersion: string;
  tasks: TaskDetail[];
}

function sortedByPosition(tasks: TaskDetail[]): TaskDetail[] {
  return [...tasks].sort((a, b) => (a.position ?? 0) - (b.position ?? 0));
}

/** Column metadata is Projects-owned (`project_board_columns`, fetched from `api.projects.board`); the cards on it
 * are real `TaskManagement.Tasks` rows (`api.tasks.list({ projectId })`) — not a project-local copy of a task
 * (D-041). The two are combined here into one column-shaped view for the board to render. */
export function useProjectBoard(projectId: string) {
  const [columns, setColumns] = useState<BoardColumnView[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const { show: showToast } = useToast();
  // Column snapshots in flight, keyed by move id, so a failure rolls back only its own move even if others
  // completed in between.
  const snapshots = useRef(new Map<number, BoardColumnView[]>());
  const nextMoveId = useRef(0);
  // A reload of an already-rendered board keeps it mounted (no skeleton swap, no lost scroll position).
  const loadedProjectId = useRef<string | null>(null);
  // Read current columns outside setState updaters — React Strict Mode double-invokes updaters in dev, and an
  // API call inside one would fire twice (two PATCHes → DbUpdateConcurrencyException on the loser).
  const columnsRef = useRef(columns);
  columnsRef.current = columns;

  useEffect(() => {
    const controller = new AbortController();
    const isRefresh = loadedProjectId.current === projectId;
    if (isRefresh) {
      setRefreshing(true);
    } else {
      setColumns(null);
      setLoading(true);
      setError(null);
    }
    Promise.all([
      api.projects.board(projectId, controller.signal),
      collectPages(
        (page) =>
          api.tasks.list(
            { projectId, page, pageSize: TASK_PAGE_SIZE, includeArchived: false },
            controller.signal,
          ),
        TASK_MAX_PAGES,
      ),
    ])
      .then(([board, taskResult]) => {
        if (taskResult.truncated) {
          showToast(
            "This board has more tasks than could be loaded; some may be missing.",
            "info",
          );
        }
        const byColumn = new Map<string, TaskDetail[]>();
        for (const task of taskResult.items) {
          if (!task.columnId) continue;
          const bucket = byColumn.get(task.columnId);
          if (bucket) bucket.push(task);
          else byColumn.set(task.columnId, [task]);
        }
        setColumns(
          board.columns
            .slice()
            .sort((a: ProjectBoardColumnSummary, b: ProjectBoardColumnSummary) => a.order - b.order)
            .map((column) => ({
              id: column.id,
              name: column.name,
              order: column.order,
              rowVersion: column.rowVersion,
              tasks: sortedByPosition(byColumn.get(column.id) ?? []),
            })),
        );
        setError(null);
        loadedProjectId.current = projectId;
      })
      .catch((caught) => {
        if (isAbort(caught)) return;
        const message = describeApiError(caught, "The board could not be loaded.");
        if (isRefresh) showToast(message, "error");
        else setError(message);
      })
      .finally(() => {
        if (controller.signal.aborted) return;
        setLoading(false);
        setRefreshing(false);
      });
    return () => controller.abort();
  }, [projectId, reloadKey, showToast]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);

  /** Applies a task edited elsewhere (the detail panel) in place, instead of refetching the whole board. A task
   * that was archived, left this project or moved to an unknown column is dropped from the board. */
  const replaceTask = useCallback(
    (updated: TaskDetail) => {
      setColumns((current) => {
        if (!current) return current;
        const staysOnBoard =
          updated.archivedAt == null &&
          updated.projectId === projectId &&
          current.some((column) => column.id === updated.columnId);
        return current.map((column) => {
          const index = column.tasks.findIndex((task) => task.id === updated.id);
          const belongsHere = staysOnBoard && column.id === updated.columnId;
          if (index !== -1) {
            if (!belongsHere) {
              return { ...column, tasks: column.tasks.filter((task) => task.id !== updated.id) };
            }
            const tasks = [...column.tasks];
            tasks[index] = updated;
            return { ...column, tasks };
          }
          if (belongsHere) {
            return { ...column, tasks: sortedByPosition([...column.tasks, updated]) };
          }
          return column;
        });
      });
    },
    [projectId],
  );

  /** `targetIndex` is where the card should land among the target column's OTHER cards (0 = first). */
  const moveTask = useCallback(
    (taskId: string, targetColumnId: string, targetIndex: number) => {
      if (isPendingTaskId(taskId)) return;

      const current = columnsRef.current;
      if (!current) return;

      const sourceColumn = current.find((column) =>
        column.tasks.some((task) => task.id === taskId),
      );
      const task = sourceColumn?.tasks.find((t) => t.id === taskId);
      if (!sourceColumn || !task) return;

      const targetColumn = current.find((column) => column.id === targetColumnId);
      if (!targetColumn) return;

      const targetSiblings = targetColumn.tasks.filter((t) => t.id !== taskId);
      const position = computeDropPosition(
        targetSiblings.map((t) => t.position ?? 0),
        targetIndex,
      );
      const movedTask: TaskDetail = { ...task, columnId: targetColumnId, position };

      const moveId = ++nextMoveId.current;
      snapshots.current.set(moveId, current);

      const next = current.map((column) => {
        if (column.id === sourceColumn.id && column.id === targetColumn.id) {
          const withoutMoved = column.tasks.filter((t) => t.id !== taskId);
          withoutMoved.splice(targetIndex, 0, movedTask);
          return { ...column, tasks: withoutMoved };
        }
        if (column.id === sourceColumn.id) {
          return { ...column, tasks: column.tasks.filter((t) => t.id !== taskId) };
        }
        if (column.id === targetColumn.id) {
          const withMoved = [...column.tasks];
          withMoved.splice(targetIndex, 0, movedTask);
          return { ...column, tasks: withMoved };
        }
        return column;
      });

      setColumns(next);

      api.projects
        .moveCard(taskId, { columnId: targetColumnId, position })
        .catch((caught) => {
          if (isAbort(caught)) return;
          const rollback = snapshots.current.get(moveId);
          if (rollback) setColumns(rollback);
          showToast(
            describeApiError(caught, "Could not move that task. It has been put back."),
            "error",
          );
        })
        .finally(() => {
          snapshots.current.delete(moveId);
        });
    },
    [showToast],
  );

  /** Quick-add from a column footer: appends a placeholder card immediately, replaces it with the real one (or
   * drops it) once the request settles. There is no Projects-owned "create card" endpoint (D-034: TaskManagement
   * is the sole writer of `tasks`) — this creates a real Task via `api.tasks.create`, with `projectId`/`columnId`
   * set so it lands on this board. TaskManagement requires at least one assignee and a real IANA `timeZoneId`
   * ("UTC" alone is rejected; the browser's own zone almost always qualifies, "Etc/UTC" is the one known
   * exception), so the quick-add self-assigns the caller and defaults the deadline to a week out — both are
   * editable immediately afterward from the same detail panel the global Tasks feature uses. */
  const createCard = useCallback(
    async (columnId: string, title: string, myEmployeeId: string | null) => {
      if (!myEmployeeId) {
        showToast("Could not add that task: your employee id is unknown.", "error");
        return;
      }

      const placeholderId = `pending-${Date.now()}`;
      let position = 0;
      const now = new Date().toISOString();
      const deadlineAt = new Date(Date.now() + 7 * 86_400_000).toISOString();
      const browserZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
      const timeZoneId = browserZone === "UTC" ? "Etc/UTC" : browserZone;

      setColumns((current) => {
        if (!current) return current;
        return current.map((column) => {
          if (column.id !== columnId) return column;
          position = positionAfter(column.tasks.at(-1)?.position ?? undefined);
          const placeholder: TaskDetail = {
            id: placeholderId,
            title,
            description: null,
            priority: "Normal",
            deadlineAt,
            timeZoneId,
            createdByEmployeeId: myEmployeeId,
            createdAt: now,
            updatedAt: now,
            cancelledAt: null,
            cancelledByEmployeeId: null,
            archivedAt: null,
            archivedByEmployeeId: null,
            rowVersion: "",
            workflowStatus: "PendingAcceptance",
            timelineStatus: "OnTrack",
            assignments: [],
            projectId,
            columnId,
            position,
          };
          return { ...column, tasks: [...column.tasks, placeholder] };
        });
      });

      try {
        const created = await api.tasks.create({
          title,
          priority: "Normal",
          deadlineAt,
          timeZoneId,
          assigneeEmployeeIds: [myEmployeeId],
          projectId,
          columnId,
          position,
        });
        setColumns((current) =>
          current?.map((column) =>
            column.id !== columnId
              ? column
              : {
                  ...column,
                  tasks: column.tasks.map((task) =>
                    task.id === placeholderId ? created : task,
                  ),
                },
          ) ?? current,
        );
      } catch (caught) {
        setColumns((current) =>
          current?.map((column) =>
            column.id !== columnId
              ? column
              : {
                  ...column,
                  tasks: column.tasks.filter((task) => task.id !== placeholderId),
                },
          ) ?? current,
        );
        showToast(describeApiError(caught, "Could not add that task."), "error");
      }
    },
    [projectId, showToast],
  );

  /** Appends the new column once the server assigns its id/order/rowVersion - not optimistic (there is no local
   * id to render meaningfully before the server responds), but the caller's own "adding…" UI state covers the
   * brief wait. */
  const addColumn = useCallback(
    async (name: string) => {
      try {
        const created = await api.projects.addColumn(projectId, { name });
        setColumns((current) =>
          current
            ? [...current, { id: created.id, name: created.name, order: created.order, rowVersion: created.rowVersion, tasks: [] }]
            : current,
        );
      } catch (caught) {
        showToast(describeApiError(caught, "Could not add that column."), "error");
      }
    },
    [projectId, showToast],
  );

  /** Optimistic rename with snapshot rollback, mirroring moveTask. The server's response carries the column's
   * freshly-rotated rowVersion, which replaces the local one so a follow-up rename doesn't spuriously 409. */
  const renameColumn = useCallback(
    async (columnId: string, name: string) => {
      let rowVersion: string | null = null;
      let previous: BoardColumnView[] | null = null;
      setColumns((current) => {
        if (!current) return current;
        const column = current.find((c) => c.id === columnId);
        if (!column) return current;
        rowVersion = column.rowVersion;
        previous = current;
        return current.map((c) => (c.id === columnId ? { ...c, name } : c));
      });
      if (rowVersion === null) return;

      try {
        const updated = await api.projects.renameColumn(projectId, columnId, { name, rowVersion });
        setColumns((current) =>
          current?.map((c) => (c.id === columnId ? { ...c, name: updated.name, rowVersion: updated.rowVersion } : c)) ??
          current,
        );
      } catch (caught) {
        if (previous) setColumns(previous);
        showToast(describeApiError(caught, "Could not rename that column."), "error");
      }
    },
    [projectId, showToast],
  );

  /** Optimistic column-order swap with rollback. The full current id set is sent every time (the backend's own
   * concurrency guard for reordering - see DatabaseProjectsCommandService.ReorderColumnsAsync). */
  const reorderColumns = useCallback(
    async (orderedIds: string[]) => {
      let previous: BoardColumnView[] | null = null;
      setColumns((current) => {
        if (!current) return current;
        previous = current;
        const byId = new Map(current.map((c) => [c.id, c]));
        const next = orderedIds.map((id) => byId.get(id)).filter((c): c is BoardColumnView => c != null);
        return next.length === current.length ? next : current;
      });

      try {
        const updated = await api.projects.reorderColumns(projectId, { columnIds: orderedIds });
        const rowVersionById = new Map(updated.map((c) => [c.id, c.rowVersion]));
        setColumns((current) =>
          current?.map((c) => ({ ...c, rowVersion: rowVersionById.get(c.id) ?? c.rowVersion })) ?? current,
        );
      } catch (caught) {
        if (previous) setColumns(previous);
        showToast(describeApiError(caught, "Could not reorder the columns. They have been put back."), "error");
      }
    },
    [projectId, showToast],
  );

  /** Optimistic removal with rollback. The server enforces "no active tasks" / "not the last column" - on a 422
   * the column is restored and the server's own detail message (surfaced via describeApiError) explains why. */
  const deleteColumn = useCallback(
    async (columnId: string) => {
      let previous: BoardColumnView[] | null = null;
      setColumns((current) => {
        if (!current) return current;
        previous = current;
        return current.filter((c) => c.id !== columnId);
      });

      try {
        await api.projects.deleteColumn(projectId, columnId);
      } catch (caught) {
        if (previous) setColumns(previous);
        showToast(describeApiError(caught, "Could not delete that column."), "error");
      }
    },
    [projectId, showToast],
  );

  return {
    columns,
    loading,
    refreshing,
    error,
    reload,
    replaceTask,
    moveTask,
    createCard,
    addColumn,
    renameColumn,
    reorderColumns,
    deleteColumn,
  };
}
