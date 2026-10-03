"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { api, describeApiError } from "@/shared/lib/api";
import type {
  TaskAssignmentStatus,
  TaskDetail,
  TaskListResult,
  TaskPriority,
  TaskTimelineStatus,
} from "@/shared/lib/api";
import {
  TASK_ASSIGNMENT_STATUSES,
  TASK_PRIORITIES,
  TASK_TIMELINE_STATUSES,
} from "@/shared/lib/api/types/tasks.types";
import { Notice } from "@/shared/components/data-panels/Notice";
import { SidePanel } from "@/shared/components/ui";
import { humanize } from "@/shared/components/data-panels/format";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { SEEDED_DEPARTMENTS } from "@/shared/components/data-panels/departments";
import { TaskDetailPanel } from "./TaskDetailPanel";
import { TaskFormModal } from "./TaskFormModal";
import { TaskCard, TaskCardSkeleton } from "./TaskCard";
import { TasksBoardView } from "./TasksBoardView";
import { TASK_GROUPS, groupOf } from "./tasks.utils";
import { useEffectivePermissions } from "@/shared/hooks/useEffectivePermissions";
import {
  canAssignAnyTaskEmployee,
  canCreateTasks,
  canViewAllTasks,
  headDepartmentIds,
  isCeo,
  isGlobalAdministration,
} from "@/shared/lib/authorization";

type TasksView = "list" | "board";

const PAGE_SIZE = 24;

const selectClass =
  "min-h-9 cursor-pointer rounded-lg border border-asquare-input bg-asquare-panel px-2.5 py-1.5 text-xs text-primary outline-none focus:border-asquare-primary";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

export default function Tasks({
  createRequest = 0,
}: {
  createRequest?: number;
}) {
  const directory = useEmployeeDirectory();
  const permissions = useEffectivePermissions();
  const canCreate = canCreateTasks(permissions);
  const canViewAll = canViewAllTasks(permissions);
  const canFilterByDepartment =
    isCeo(permissions) || isGlobalAdministration(permissions);
  const assignablePeople = useMemo(() => {
    if (canAssignAnyTaskEmployee(permissions)) return directory.people;
    const departments = headDepartmentIds(permissions);
    return directory.people.filter(
      (person) => person.department && departments.has(person.department.id),
    );
  }, [directory.people, permissions]);
  const [priority, setPriority] = useState<TaskPriority | "">("");
  const [timeline, setTimeline] = useState<TaskTimelineStatus | "">("");
  const [assignmentStatus, setAssignmentStatus] = useState<
    TaskAssignmentStatus | ""
  >("");
  const [departmentId, setDepartmentId] = useState("");
  const [mineOnly, setMineOnly] = useState(false);
  const [includeArchived, setIncludeArchived] = useState(false);
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<TaskListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [expanded, setExpanded] = useState<Set<string>>(() => new Set());
  const [creating, setCreating] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [view, setView] = useState<TasksView>("list");
  const [openId, setOpenId] = useState<string | null>(null);
  const [deepLinkedTask, setDeepLinkedTask] = useState<TaskDetail | null>(null);

  useEffect(() => {
    if (createRequest > 0 && canCreate) setCreating(true);
  }, [canCreate, createRequest]);

  useEffect(() => {
    if (permissions !== null && !canViewAll) setMineOnly(true);
  }, [canViewAll, permissions]);

  useEffect(() => {
    const taskId = new URLSearchParams(window.location.search).get("task");
    if (!taskId) return;

    const controller = new AbortController();
    setOpenId(taskId);
    api.tasks
      .byId(taskId, controller.signal)
      .then((task) => {
        if (task) {
          setDeepLinkedTask(task);
        } else {
          setOpenId(null);
          setNotice("That task no longer exists or is not visible to you.");
        }
      })
      .catch((caught) => {
        if (!isAbort(caught)) {
          setOpenId(null);
          setNotice(describeApiError(caught, "That task could not be opened."));
        }
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    api.tasks
      .list(
        {
          page,
          pageSize: PAGE_SIZE,
          includeArchived,
          priority: priority || null,
          timelineStatus: timeline || null,
          assignmentStatus: assignmentStatus || null,
          departmentId: canFilterByDepartment ? departmentId || null : null,
          assigneeEmployeeId: mineOnly ? directory.myEmployeeId : null,
        },
        controller.signal,
      )
      .then((data) => {
        setResult(data);
        setError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught))
          setError(describeApiError(caught, "Tasks could not be loaded."));
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [
    page,
    priority,
    timeline,
    assignmentStatus,
    departmentId,
    canFilterByDepartment,
    mineOnly,
    includeArchived,
    directory.myEmployeeId,
    reloadKey,
  ]);

  const toggle = useCallback((id: string) => {
    setExpanded((current) => {
      const next = new Set(current);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }, []);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);
  const resetPage = () => setPage(1);

  // Keep the row and its open details current without a full reload.
  const patchRow = useCallback((updated: TaskDetail) => {
    setResult((current) =>
      current
        ? {
            ...current,
            items: current.items.map((item) =>
              item.id === updated.id ? updated : item,
            ),
          }
        : current,
    );
    setDeepLinkedTask((current) =>
      current?.id === updated.id ? updated : current,
    );
  }, []);

  const totalPages = result
    ? Math.max(1, Math.ceil(result.totalCount / result.pageSize))
    : 1;
  const hasFilters = Boolean(
    priority ||
      timeline ||
      assignmentStatus ||
      departmentId ||
      mineOnly ||
      includeArchived,
  );

  const grouped = useMemo(() => {
    const items = [...(result?.items ?? [])].sort((a, b) =>
      a.deadlineAt.localeCompare(b.deadlineAt),
    );
    return TASK_GROUPS.map((group) => ({
      ...group,
      tasks: items.filter((task) => groupOf(task) === group.key),
    })).filter((group) => group.tasks.length > 0);
  }, [result]);

  const openTask =
    result?.items.find((task) => task.id === openId) ?? deepLinkedTask;

  const closeOpenTask = () => {
    setOpenId(null);
    setDeepLinkedTask(null);
    const url = new URL(window.location.href);
    if (!url.searchParams.has("task")) return;
    url.searchParams.delete("task");
    window.history.replaceState(
      null,
      "",
      `${url.pathname}${url.search}${url.hash}`,
    );
  };

  const clearFilters = () => {
    setPriority("");
    setTimeline("");
    setAssignmentStatus("");
    setDepartmentId("");
    setMineOnly(false);
    setIncludeArchived(false);
    resetPage();
  };

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold text-primary">Tasks</h1>
          <p className="mt-1 text-xs text-muted">
            {result
              ? `${result.totalCount} task${result.totalCount === 1 ? "" : "s"}${hasFilters ? " match your filters" : ""}`
              : "Assignments, deadlines and progress"}
          </p>
        </div>
        {canCreate ? (
          <button
            type="button"
            onClick={() => setCreating(true)}
            className="min-h-10 cursor-pointer rounded-lg bg-asquare-primary px-4 text-sm font-semibold text-on-primary transition-colors duration-200 hover:bg-asquare-primary-600 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-primary focus-visible:ring-offset-2"
          >
            New task
          </button>
        ) : null}
      </header>

      <div className="flex flex-wrap items-center gap-2">
        {canViewAll ? <div
          role="group"
          aria-label="Scope"
          className="flex rounded-lg border border-asquare-input p-0.5 text-xs font-semibold"
        >
          {[
            { label: "Everyone", value: false },
            { label: "Assigned to me", value: true },
          ].map((option) => (
            <button
              key={option.label}
              type="button"
              aria-pressed={mineOnly === option.value}
              disabled={option.value && !directory.myEmployeeId}
              onClick={() => {
                setMineOnly(option.value);
                resetPage();
              }}
              className={`min-h-8 cursor-pointer rounded-md px-3 transition-colors duration-200 disabled:cursor-not-allowed disabled:opacity-50 ${
                mineOnly === option.value
                  ? "bg-asquare-primary text-on-primary"
                  : "text-muted hover:text-primary"
              }`}
            >
              {option.label}
            </button>
          ))}
        </div> : null}
        <div
          role="group"
          aria-label="View"
          className="flex rounded-lg border border-asquare-input p-0.5 text-xs font-semibold"
        >
          {(
            [
              { label: "List", value: "list" },
              { label: "Board", value: "board" },
            ] as const
          ).map((option) => (
            <button
              key={option.value}
              type="button"
              aria-pressed={view === option.value}
              onClick={() => setView(option.value)}
              className={`min-h-8 cursor-pointer rounded-md px-3 transition-colors duration-200 ${
                view === option.value
                  ? "bg-asquare-primary text-on-primary"
                  : "text-muted hover:text-primary"
              }`}
            >
              {option.label}
            </button>
          ))}
        </div>
        <select
          aria-label="Priority"
          value={priority}
          onChange={(event) => {
            setPriority(event.target.value as TaskPriority | "");
            resetPage();
          }}
          className={selectClass}
        >
          <option value="">Any priority</option>
          {TASK_PRIORITIES.map((value) => (
            <option key={value}>{value}</option>
          ))}
        </select>
        <select
          aria-label="Deadline status"
          value={timeline}
          onChange={(event) => {
            setTimeline(event.target.value as TaskTimelineStatus | "");
            resetPage();
          }}
          className={selectClass}
        >
          <option value="">Any deadline status</option>
          {TASK_TIMELINE_STATUSES.map((value) => (
            <option key={value} value={value}>
              {humanize(value)}
            </option>
          ))}
        </select>
        {canFilterByDepartment && (
          <select
            aria-label="Department"
            value={departmentId}
            onChange={(event) => {
              setDepartmentId(event.target.value);
              resetPage();
            }}
            className={selectClass}
          >
            <option value="">Any department</option>
            {SEEDED_DEPARTMENTS.map((department) => (
              <option key={department.id} value={department.id}>
                {department.label}
              </option>
            ))}
          </select>
        )}
        <select
          aria-label="Assignment status"
          value={assignmentStatus}
          onChange={(event) => {
            setAssignmentStatus(
              event.target.value as TaskAssignmentStatus | "",
            );
            resetPage();
          }}
          className={selectClass}
        >
          <option value="">Any assignment status</option>
          {TASK_ASSIGNMENT_STATUSES.map((value) => (
            <option key={value} value={value}>
              {humanize(value)}
            </option>
          ))}
        </select>
        <label className="flex min-h-9 cursor-pointer items-center gap-1.5 text-xs text-muted">
          <input
            type="checkbox"
            checked={includeArchived}
            onChange={(event) => {
              setIncludeArchived(event.target.checked);
              resetPage();
            }}
          />
          Include archived
        </label>
        {hasFilters && (
          <button
            type="button"
            onClick={clearFilters}
            className="cursor-pointer text-xs font-semibold text-asquare-accent hover:underline"
          >
            Clear filters
          </button>
        )}
      </div>

      {notice && <Notice tone="info">{notice}</Notice>}
      {error && (
        <Notice
          tone="error"
          action={
            <button
              type="button"
              onClick={reload}
              className="cursor-pointer font-semibold underline"
            >
              Retry
            </button>
          }
        >
          {error}
        </Notice>
      )}
      {directory.failed && (
        <Notice tone="warning">
          The employee directory could not be loaded, so people appear as ids
          and cannot be picked.
        </Notice>
      )}

      {loading && !result && (
        <div className="grid gap-3" aria-busy="true" aria-label="Loading tasks">
          {Array.from({ length: 6 }, (_, index) => (
            <TaskCardSkeleton key={index} />
          ))}
        </div>
      )}

      {result && result.items.length === 0 && !loading && (
        <div className="rounded-xl border border-dashed border-asquare-border px-6 py-14 text-center">
          <p className="font-semibold text-primary">
            {hasFilters ? "No tasks match these filters" : "No tasks yet"}
          </p>
          <p className="mt-1 text-xs text-muted">
            {hasFilters
              ? "Try loosening a filter."
              : "Create a task and assign it to someone to get started."}
          </p>
          {hasFilters || canCreate ? (
            <button
              type="button"
              onClick={hasFilters ? clearFilters : () => setCreating(true)}
              className="mt-4 min-h-10 cursor-pointer rounded-lg border border-asquare-input px-4 text-xs font-semibold text-primary hover:bg-asquare-primary/10"
            >
              {hasFilters ? "Clear filters" : "New task"}
            </button>
          ) : null}
        </div>
      )}

      <div
        className={
          loading && result
            ? "opacity-60 transition-opacity"
            : "transition-opacity"
        }
      >
        {view === "board" ? (
          <TasksBoardView
            groups={grouped}
            nameOf={directory.nameOf}
            onOpen={(id) => {
              setDeepLinkedTask(null);
              setOpenId(id);
            }}
          />
        ) : (
          grouped.map((group) => (
            <section
              key={group.key}
              aria-labelledby={`tasks-${group.key}`}
              className="mb-8 last:mb-0"
            >
              <div className="mb-3 flex items-baseline gap-2">
                <h2
                  id={`tasks-${group.key}`}
                  className="text-sm font-semibold text-primary"
                >
                  {group.title}
                </h2>
                <span className="text-xs text-subtle">{group.tasks.length}</span>
              </div>
              <div className="grid gap-3">
                {group.tasks.map((task) => (
                  <TaskCard
                    key={task.id}
                    task={task}
                    nameOf={directory.nameOf}
                    expanded={expanded.has(task.id)}
                    onToggle={() => toggle(task.id)}
                  >
                    <TaskDetailPanel
                      task={task}
                      people={directory.people}
                      nameOf={directory.nameOf}
                      myEmployeeId={directory.myEmployeeId}
                      onChanged={patchRow}
                    />
                  </TaskCard>
                ))}
              </div>
            </section>
          ))
        )}
      </div>

      {openId && openTask && (
        <SidePanel title={openTask.title} onClose={closeOpenTask}>
          <TaskDetailPanel
            task={openTask}
            people={directory.people}
            nameOf={directory.nameOf}
            myEmployeeId={directory.myEmployeeId}
            onChanged={patchRow}
          />
        </SidePanel>
      )}

      {result && totalPages > 1 && (
        <div className="flex items-center justify-between text-xs text-muted">
          <span>
            Page {result.page} of {totalPages}
          </span>
          <div className="flex gap-2">
            <button
              type="button"
              disabled={page <= 1 || loading}
              onClick={() => setPage((current) => current - 1)}
              className="min-h-9 cursor-pointer rounded-lg border border-asquare-input px-3 font-semibold disabled:cursor-not-allowed disabled:opacity-40"
            >
              Previous
            </button>
            <button
              type="button"
              disabled={page >= totalPages || loading}
              onClick={() => setPage((current) => current + 1)}
              className="min-h-9 cursor-pointer rounded-lg border border-asquare-input px-3 font-semibold disabled:cursor-not-allowed disabled:opacity-40"
            >
              Next
            </button>
          </div>
        </div>
      )}

      {creating && (
        <TaskFormModal
          people={assignablePeople}
          onClose={() => setCreating(false)}
          onSaved={(created) => {
            setCreating(false);
            setNotice(`Task "${created.title}" created.`);
            setPage(1);
            reload();
          }}
        />
      )}
    </div>
  );
}
