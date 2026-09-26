"use client";

import { useCallback, useEffect, useState } from "react";
import { Badge, Panel } from "@/shared/components/ui";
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
import { formatInstant, humanize } from "@/shared/components/data-panels/format";
import { useEmployeeDirectory } from "@/shared/components/data-panels/useEmployeeDirectory";
import { TaskDetailModal } from "./TaskDetailModal";
import { TaskFormModal } from "./TaskFormModal";
import {
  assignmentTone,
  priorityTone,
  timelineTone,
  workflowTone,
} from "./tasks.utils";

const PAGE_SIZE = 25;

const selectClass =
  "rounded-lg border border-slate-200 bg-white px-2.5 py-1.5 text-xs text-slate-700 outline-none focus:border-brand-500";

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

export default function Tasks({ createRequest = 0 }: { createRequest?: number }) {
  const directory = useEmployeeDirectory();
  const [priority, setPriority] = useState<TaskPriority | "">("");
  const [timeline, setTimeline] = useState<TaskTimelineStatus | "">("");
  const [assignmentStatus, setAssignmentStatus] = useState<TaskAssignmentStatus | "">("");
  const [mineOnly, setMineOnly] = useState(false);
  const [includeArchived, setIncludeArchived] = useState(false);
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<TaskListResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [selected, setSelected] = useState<TaskDetail | null>(null);
  const [creating, setCreating] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  useEffect(() => {
    if (createRequest > 0) setCreating(true);
  }, [createRequest]);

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
          assigneeEmployeeId: mineOnly ? directory.myEmployeeId : null,
        },
        controller.signal,
      )
      .then((data) => {
        setResult(data);
        setError(null);
      })
      .catch((caught) => {
        if (!isAbort(caught)) setError(describeApiError(caught, "Tasks could not be loaded."));
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [page, priority, timeline, assignmentStatus, mineOnly, includeArchived, directory.myEmployeeId, reloadKey]);

  const reload = useCallback(() => setReloadKey((key) => key + 1), []);
  const resetPage = () => setPage(1);

  // Keep the row behind an open modal current without a full reload.
  const patchRow = useCallback((updated: TaskDetail) => {
    setResult((current) =>
      current
        ? {
            ...current,
            items: current.items.map((item) => (item.id === updated.id ? updated : item)),
          }
        : current,
    );
  }, []);

  const totalPages = result ? Math.max(1, Math.ceil(result.totalCount / result.pageSize)) : 1;

  return (
    <div className="space-y-4">
      <Panel
        title="Task Management"
        sub="Assignments, deadlines and progress from the tasks service"
        action={
          <button
            type="button"
            onClick={() => setCreating(true)}
            className="text-xs font-semibold text-brand-600"
          >
            New task
          </button>
        }
      >
        <div className="space-y-3 px-5 pb-5">
          <div className="flex flex-wrap items-center gap-2">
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
              aria-label="Timeline"
              value={timeline}
              onChange={(event) => {
                setTimeline(event.target.value as TaskTimelineStatus | "");
                resetPage();
              }}
              className={selectClass}
            >
              <option value="">Any timeline</option>
              {TASK_TIMELINE_STATUSES.map((value) => (
                <option key={value} value={value}>
                  {humanize(value)}
                </option>
              ))}
            </select>
            <select
              aria-label="Assignment status"
              value={assignmentStatus}
              onChange={(event) => {
                setAssignmentStatus(event.target.value as TaskAssignmentStatus | "");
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
            <label className="flex items-center gap-1.5 text-xs text-slate-600">
              <input
                type="checkbox"
                checked={mineOnly}
                disabled={!directory.myEmployeeId}
                onChange={(event) => {
                  setMineOnly(event.target.checked);
                  resetPage();
                }}
              />
              Assigned to me
            </label>
            <label className="flex items-center gap-1.5 text-xs text-slate-600">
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
          </div>

          {notice && <Notice tone="info">{notice}</Notice>}
          {error && (
            <Notice
              tone="error"
              action={
                <button type="button" onClick={reload} className="font-semibold underline">
                  Retry
                </button>
              }
            >
              {error}
            </Notice>
          )}
          {directory.failed && (
            <Notice tone="warning">
              The employee directory could not be loaded, so people appear as ids and cannot be picked.
            </Notice>
          )}
        </div>

        <div className="overflow-x-auto">
          <table className="w-full min-w-[820px]">
            <thead className="table-head">
              <tr>
                <th className="px-5 py-3">Task</th>
                <th>Priority</th>
                <th>Status</th>
                <th>Assignees</th>
                <th>Deadline</th>
              </tr>
            </thead>
            <tbody>
              {loading && !result && (
                <tr>
                  <td colSpan={5} className="px-5 py-8 text-center text-xs text-slate-400">
                    Loading tasks...
                  </td>
                </tr>
              )}
              {result && result.items.length === 0 && !loading && (
                <tr>
                  <td colSpan={5} className="px-5 py-8 text-center text-xs text-slate-400">
                    No tasks match these filters.
                  </td>
                </tr>
              )}
              {result?.items.map((task) => (
                <tr
                  key={task.id}
                  tabIndex={0}
                  onClick={() => setSelected(task)}
                  onKeyDown={(event) => {
                    if (event.key === "Enter") setSelected(task);
                  }}
                  className="cursor-pointer border-b border-slate-50 last:border-0 hover:bg-slate-50/60"
                >
                  <td className="px-5 py-4">
                    <p className="font-medium">{task.title}</p>
                    {task.description && (
                      <p className="mt-0.5 max-w-xs truncate text-xs text-slate-400">
                        {task.description}
                      </p>
                    )}
                    {task.archivedAt && <Badge tone="slate">Archived</Badge>}
                  </td>
                  <td>
                    <Badge tone={priorityTone[task.priority]}>{task.priority}</Badge>
                  </td>
                  <td>
                    <div className="flex flex-wrap gap-1">
                      <Badge tone={workflowTone[task.workflowStatus]}>
                        {humanize(task.workflowStatus)}
                      </Badge>
                      <Badge tone={timelineTone[task.timelineStatus]}>
                        {humanize(task.timelineStatus)}
                      </Badge>
                    </div>
                  </td>
                  <td>
                    <div className="space-y-1 text-xs">
                      {task.assignments
                        .filter((a) => a.status !== "Withdrawn" && a.status !== "Replaced")
                        .map((assignment) => (
                          <div key={assignment.id} className="flex items-center gap-1.5">
                            <span>{directory.nameOf(assignment.assigneeEmployeeId)}</span>
                            <Badge tone={assignmentTone[assignment.status]}>
                              {humanize(assignment.status)}
                            </Badge>
                          </div>
                        ))}
                    </div>
                  </td>
                  <td className="text-xs text-slate-500">
                    {formatInstant(task.deadlineAt, task.timeZoneId)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        {result && result.totalCount > 0 && (
          <div className="flex items-center justify-between px-5 py-3 text-xs text-slate-500">
            <span>
              {result.totalCount} task{result.totalCount === 1 ? "" : "s"} - page {result.page} of{" "}
              {totalPages}
            </span>
            <div className="flex gap-2">
              <button
                type="button"
                disabled={page <= 1 || loading}
                onClick={() => setPage((current) => current - 1)}
                className="rounded border px-3 py-1 font-semibold disabled:opacity-40"
              >
                Previous
              </button>
              <button
                type="button"
                disabled={page >= totalPages || loading}
                onClick={() => setPage((current) => current + 1)}
                className="rounded border px-3 py-1 font-semibold disabled:opacity-40"
              >
                Next
              </button>
            </div>
          </div>
        )}
      </Panel>

      {creating && (
        <TaskFormModal
          people={directory.people}
          onClose={() => setCreating(false)}
          onSaved={(created) => {
            setCreating(false);
            setNotice(`Task "${created.title}" created.`);
            setPage(1);
            reload();
          }}
        />
      )}

      {selected && (
        <TaskDetailModal
          initial={selected}
          people={directory.people}
          nameOf={directory.nameOf}
          myEmployeeId={directory.myEmployeeId}
          onClose={() => {
            setSelected(null);
            reload();
          }}
          onChanged={patchRow}
        />
      )}
    </div>
  );
}
